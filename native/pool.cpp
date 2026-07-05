#include "pool.h"

#include "json_user.h"
#include "native_logging.h"

#include <algorithm>
#include <chrono>
#include <sstream>
#include <stdexcept>

namespace
{
constexpr size_t MaxHandlesPerKey = 4;
constexpr size_t MaxTotalHandles = 8;
constexpr auto WaitPollInterval = std::chrono::milliseconds(100);

class CancellableKeepAlive : public KeepAlive
{
    std::atomic<bool>* _cancelFlag;

public:
    explicit CancellableKeepAlive(std::atomic<bool>* cancelFlag) : _cancelFlag(cancelFlag) {}

    int IsAlive() override
    {
        if (_cancelFlag && _cancelFlag->load())
        {
            return 0;
        }

        return 1;
    }
};

struct PooledConnection
{
    ClientApi api;
    Error initErr;
    std::string connectionKey;
    bool isInitialized = false;
    bool isTagged = true;
    uint64_t generation = 0;

    explicit PooledConnection(const std::string& key, bool tagged, uint64_t bucketGeneration)
        : connectionKey(key), isTagged(tagged), generation(bucketGeneration)
    {
    }
};

struct ConnectionBucket
{
    std::string connectionKey;
    bool isTagged = true;
    std::mutex mutex;
    std::condition_variable cv;
    std::vector<std::unique_ptr<PooledConnection>> idleConnections;
    size_t handleCount = 0;
    size_t inUseCount = 0;
    size_t creatingCount = 0;
    uint64_t generation = 0;

    explicit ConnectionBucket(const std::string& key, bool tagged)
        : connectionKey(key), isTagged(tagged)
    {
    }
};

struct PendingRequest
{
    uint64_t requestId;
    std::string connectionKey;
    std::string port;
    std::string user;
    std::string client;
    std::string password;
    std::string command;
    std::vector<std::string> args;
    P4OutputCb callback;
    P4ProgressCb progressCallback;
    P4InputCb inputCallback;
    void* userData;
    std::promise<int> result;
    bool useRawOutput = false;
    std::atomic<bool> cancelled{false};

    PendingRequest(uint64_t id, const std::string& p, const std::string& u, const std::string& c,
                   const std::string& pass, const std::string& cmd,
                   const std::vector<std::string>& a, P4OutputCb cb, void* ud, bool raw = false,
                   P4ProgressCb progressCb = nullptr,
                   P4InputCb inputCb = nullptr)
        : requestId(id),
          port(p),
          user(u),
          client(c),
          password(pass),
          command(cmd),
          args(a),
          callback(cb),
          progressCallback(progressCb),
          inputCallback(inputCb),
          userData(ud),
          useRawOutput(raw)
    {
        connectionKey = p + ":" + u + ":" + c;
        if (raw)
        {
            connectionKey += ":raw";
        }
    }
};

struct CheckedOutConnection
{
    std::shared_ptr<ConnectionBucket> bucket;
    std::unique_ptr<PooledConnection> connection;
    int status = 0;
};

size_t DetermineWorkerCount()
{
    const unsigned int hardwareThreads = std::thread::hardware_concurrency();
    if (hardwareThreads == 0)
    {
        return 4;
    }

    return std::max<size_t>(2, std::min<size_t>(hardwareThreads, 4));
}

void SignalCancelled(const PendingRequest& request)
{
    native_logging::Log(native_logging::Level::Warning, "Pool", request.requestId, "signalling managed cancellation");
    if (!request.callback)
    {
        return;
    }

    const char* cancelJson = R"({"code":"error","severity":"3","data":"Command cancelled by user"})";
    request.callback(cancelJson, request.userData);
}

std::vector<std::string> BuildArgs(int argc, const char* const* argv)
{
    std::vector<std::string> args;
    args.reserve(argc);
    for (int i = 0; i < argc; ++i)
    {
        args.emplace_back(argv[i]);
    }

    return args;
}

std::string BuildArgsSummary(const std::vector<std::string>& args)
{
    if (args.empty())
    {
        return "<none>";
    }

    std::ostringstream stream;
    for (size_t i = 0; i < args.size(); ++i)
    {
        if (i > 0)
        {
            stream << ' ';
        }

        stream << args[i];
    }

    return stream.str();
}

void FinalizeConnection(std::unique_ptr<PooledConnection> connection)
{
    if (!connection)
    {
        return;
    }

    if (connection->isInitialized)
    {
        Error finalErr;
        connection->api.Final(&finalErr);
        connection->isInitialized = false;
    }
}

std::unique_ptr<PooledConnection> CreateConnection(const PendingRequest& request, uint64_t bucketGeneration)
{
    native_logging::Logf(
        native_logging::Level::Info,
        "Pool",
        request.requestId,
        "CreateConnection begin port=%s user=%s client=%s raw=%d",
        request.port.c_str(),
        request.user.c_str(),
        request.client.c_str(),
        request.useRawOutput ? 1 : 0);
    auto connection = std::make_unique<PooledConnection>(request.connectionKey, !request.useRawOutput, bucketGeneration);

    if (!request.port.empty())
    {
        connection->api.SetPort(request.port.c_str());
    }

    if (!request.user.empty())
    {
        connection->api.SetUser(request.user.c_str());
    }

    if (!request.client.empty())
    {
        connection->api.SetClient(request.client.c_str());
    }

    if (!request.password.empty())
    {
        connection->api.SetPassword(request.password.c_str());
    }

    if (!request.useRawOutput)
    {
        connection->api.SetProtocol("tag");
    }

    connection->api.Init(&connection->initErr);
    if (connection->initErr.Test())
    {
        StrBuf errorText;
        connection->initErr.Fmt(&errorText, EF_PLAIN);
        native_logging::Logf(
            native_logging::Level::Error,
            "Pool",
            request.requestId,
            "CreateConnection init failed: %s",
            errorText.Text());
        return nullptr;
    }

    connection->isInitialized = true;
    native_logging::Log(native_logging::Level::Info, "Pool", request.requestId, "CreateConnection success");
    return connection;
}

struct P4ConnectionPool
{
    std::unordered_map<std::string, std::shared_ptr<ConnectionBucket>> buckets;
    std::mutex bucketsMutex;

    std::mutex queueMutex;
    std::condition_variable queueCv;
    std::queue<std::unique_ptr<PendingRequest>> requestQueue;
    std::vector<std::thread> workerThreads;

    std::mutex capacityMutex;
    std::condition_variable capacityCv;
    size_t liveHandleCount = 0;
    size_t reservedHandleCount = 0;

    std::atomic<bool> shutdown{false};
    std::atomic<uint64_t> nextRequestId{1};
    std::unordered_map<uint64_t, PendingRequest*> activeRequests;
    std::mutex activeRequestsMutex;
    Error librariesInitErr;
    bool librariesInitialized = false;

    P4ConnectionPool()
    {
        native_logging::Log(native_logging::Level::Info, "Pool", 0, "creating native connection pool");
        P4Libraries::Initialize(P4LIBRARIES_INIT_ALL, &librariesInitErr);
        if (librariesInitErr.Test())
        {
            native_logging::Log(native_logging::Level::Error, "Pool", 0, "failed to initialize Perforce libraries");
            throw std::runtime_error("Failed to initialize Perforce libraries for connection pool");
        }

        librariesInitialized = true;

        const size_t workerCount = DetermineWorkerCount();
        workerThreads.reserve(workerCount);
        for (size_t i = 0; i < workerCount; ++i)
        {
            workerThreads.emplace_back(&P4ConnectionPool::ProcessRequests, this);
        }

        native_logging::Logf(native_logging::Level::Info, "Pool", 0, "connection pool created workerCount=%zu", workerCount);
    }

    ~P4ConnectionPool()
    {
        native_logging::Log(native_logging::Level::Info, "Pool", 0, "destroying native connection pool");
        shutdown = true;
        queueCv.notify_all();
        capacityCv.notify_all();

        for (const auto& thread : workerThreads)
        {
            (void)thread;
        }

        NotifyAllBuckets();

        for (auto& workerThread : workerThreads)
        {
            if (workerThread.joinable())
            {
                workerThread.join();
            }
        }

        std::vector<std::shared_ptr<ConnectionBucket>> bucketSnapshot = SnapshotBuckets();
        for (const auto& bucket : bucketSnapshot)
        {
            std::vector<std::unique_ptr<PooledConnection>> idleConnections;
            {
                std::lock_guard<std::mutex> bucketLock(bucket->mutex);
                idleConnections.swap(bucket->idleConnections);
                bucket->handleCount = 0;
                bucket->inUseCount = 0;
                bucket->creatingCount = 0;
            }

            for (auto& connection : idleConnections)
            {
                FinalizeConnection(std::move(connection));
            }
        }

        if (librariesInitialized)
        {
            Error shutdownErr;
            P4Libraries::Shutdown(P4LIBRARIES_INIT_ALL, &shutdownErr);
            librariesInitialized = false;
        }

        native_logging::Log(native_logging::Level::Info, "Pool", 0, "native connection pool destroyed");
    }

    std::vector<std::shared_ptr<ConnectionBucket>> SnapshotBuckets()
    {
        std::vector<std::shared_ptr<ConnectionBucket>> bucketSnapshot;
        std::lock_guard<std::mutex> bucketsLock(bucketsMutex);
        bucketSnapshot.reserve(buckets.size());
        for (const auto& entry : buckets)
        {
            bucketSnapshot.push_back(entry.second);
        }

        return bucketSnapshot;
    }

    void NotifyAllBuckets()
    {
        std::vector<std::shared_ptr<ConnectionBucket>> bucketSnapshot = SnapshotBuckets();
        for (const auto& bucket : bucketSnapshot)
        {
            bucket->cv.notify_all();
        }
    }

    int DropConnection(const std::string& port, const std::string& user, const std::string& client)
    {
        int dropped = 0;
        dropped += DropBucket(port + ":" + user + ":" + client);
        dropped += DropBucket(port + ":" + user + ":" + client + ":raw");
        capacityCv.notify_all();
        return dropped;
    }

    std::shared_ptr<ConnectionBucket> GetOrCreateBucket(const PendingRequest& request)
    {
        std::lock_guard<std::mutex> bucketsLock(bucketsMutex);
        auto it = buckets.find(request.connectionKey);
        if (it != buckets.end())
        {
            return it->second;
        }

        auto bucket = std::make_shared<ConnectionBucket>(request.connectionKey, !request.useRawOutput);
        buckets.emplace(request.connectionKey, bucket);
        return bucket;
    }

    int DropBucket(const std::string& key)
    {
        std::shared_ptr<ConnectionBucket> bucket;
        {
            std::lock_guard<std::mutex> bucketsLock(bucketsMutex);
            auto it = buckets.find(key);
            if (it == buckets.end())
            {
                return 0;
            }

            bucket = it->second;
        }

        std::vector<std::unique_ptr<PooledConnection>> idleConnections;
        size_t inUseCount = 0;
        {
            std::lock_guard<std::mutex> bucketLock(bucket->mutex);
            ++bucket->generation;
            idleConnections.swap(bucket->idleConnections);
            inUseCount = bucket->inUseCount;
            if (bucket->handleCount >= idleConnections.size())
            {
                bucket->handleCount -= idleConnections.size();
            }
            else
            {
                bucket->handleCount = 0;
            }

            bucket->cv.notify_all();
        }

        for (auto& connection : idleConnections)
        {
            FinalizeConnection(std::move(connection));
            ReleaseLiveHandleSlot();
        }

        int invalidated = static_cast<int>(idleConnections.size() + inUseCount);
        if (invalidated > 0)
        {
            native_logging::Logf(
                native_logging::Level::Warning,
                "Pool",
                0,
                "dropped connection bucket key=%s idle=%zu inUseMarkedStale=%zu",
                key.c_str(),
                idleConnections.size(),
                inUseCount);
        }

        return invalidated;
    }

    bool EvictOneIdleConnectionForCapacity(uint64_t requestId)
    {
        std::vector<std::shared_ptr<ConnectionBucket>> bucketSnapshot = SnapshotBuckets();
        for (const auto& bucket : bucketSnapshot)
        {
            std::unique_ptr<PooledConnection> idleConnection;
            size_t handleCount = 0;
            size_t inUseCount = 0;
            size_t idleCount = 0;
            std::string connectionKey;
            {
                std::lock_guard<std::mutex> bucketLock(bucket->mutex);
                if (bucket->idleConnections.empty())
                {
                    continue;
                }

                idleConnection = std::move(bucket->idleConnections.back());
                bucket->idleConnections.pop_back();
                if (bucket->handleCount > 0)
                {
                    --bucket->handleCount;
                }

                handleCount = bucket->handleCount;
                inUseCount = bucket->inUseCount;
                idleCount = bucket->idleConnections.size();
                connectionKey = bucket->connectionKey;
                bucket->cv.notify_all();
            }

            FinalizeConnection(std::move(idleConnection));
            ReleaseLiveHandleSlot();
            native_logging::Logf(
                native_logging::Level::Warning,
                "Pool",
                requestId,
                "evicted idle connection for global capacity key=%s handleCount=%zu inUse=%zu idle=%zu",
                connectionKey.c_str(),
                handleCount,
                inUseCount,
                idleCount);
            return true;
        }

        return false;
    }

    bool ReserveGlobalHandleSlot(const PendingRequest& request)
    {
        std::unique_lock<std::mutex> capacityLock(capacityMutex);
        while (!shutdown && !request.cancelled.load() && (liveHandleCount + reservedHandleCount) >= MaxTotalHandles)
        {
            capacityLock.unlock();
            bool evictedIdleConnection = EvictOneIdleConnectionForCapacity(request.requestId);
            capacityLock.lock();
            if (evictedIdleConnection)
            {
                continue;
            }

            native_logging::Logf(
                native_logging::Level::Debug,
                "Pool",
                request.requestId,
                "waiting for global capacity live=%zu reserved=%zu max=%zu",
                liveHandleCount,
                reservedHandleCount,
                MaxTotalHandles);
            capacityCv.wait_for(capacityLock, WaitPollInterval);
        }

        if (shutdown || request.cancelled.load())
        {
            return false;
        }

        ++reservedHandleCount;
        native_logging::Logf(
            native_logging::Level::Debug,
            "Pool",
            request.requestId,
            "reserved global handle slot live=%zu reserved=%zu",
            liveHandleCount,
            reservedHandleCount);
        return true;
    }

    void PromoteReservedHandleSlot()
    {
        std::lock_guard<std::mutex> capacityLock(capacityMutex);
        if (reservedHandleCount > 0)
        {
            --reservedHandleCount;
        }

        ++liveHandleCount;
        capacityCv.notify_all();
    }

    void ReleaseReservedHandleSlot()
    {
        std::lock_guard<std::mutex> capacityLock(capacityMutex);
        if (reservedHandleCount > 0)
        {
            --reservedHandleCount;
        }

        capacityCv.notify_all();
    }

    void ReleaseLiveHandleSlot()
    {
        std::lock_guard<std::mutex> capacityLock(capacityMutex);
        if (liveHandleCount > 0)
        {
            --liveHandleCount;
        }

        capacityCv.notify_all();
    }

    CheckedOutConnection CheckoutConnection(PendingRequest& request)
    {
        CheckedOutConnection checkedOut;
        checkedOut.bucket = GetOrCreateBucket(request);
        native_logging::Logf(
            native_logging::Level::Info,
            "Pool",
            request.requestId,
            "checkout start key=%s command=%s args=%s",
            request.connectionKey.c_str(),
            request.command.c_str(),
            BuildArgsSummary(request.args).c_str());

        while (!shutdown)
        {
            if (request.cancelled.load())
            {
                checkedOut.status = -2;
                return checkedOut;
            }

            {
                std::unique_lock<std::mutex> bucketLock(checkedOut.bucket->mutex);

                if (!checkedOut.bucket->idleConnections.empty())
                {
                    checkedOut.connection = std::move(checkedOut.bucket->idleConnections.back());
                    checkedOut.bucket->idleConnections.pop_back();
                    ++checkedOut.bucket->inUseCount;
                    native_logging::Logf(
                        native_logging::Level::Info,
                        "Pool",
                        request.requestId,
                        "reused idle connection handleCount=%zu inUse=%zu idle=%zu",
                        checkedOut.bucket->handleCount,
                        checkedOut.bucket->inUseCount,
                        checkedOut.bucket->idleConnections.size());
                    return checkedOut;
                }

                if ((checkedOut.bucket->handleCount + checkedOut.bucket->creatingCount) < MaxHandlesPerKey)
                {
                    ++checkedOut.bucket->creatingCount;
                    native_logging::Logf(
                        native_logging::Level::Debug,
                        "Pool",
                        request.requestId,
                        "creating new connection bucketHandles=%zu creating=%zu",
                        checkedOut.bucket->handleCount,
                        checkedOut.bucket->creatingCount);
                }
                else
                {
                    native_logging::Logf(
                        native_logging::Level::Debug,
                        "Pool",
                        request.requestId,
                        "waiting for bucket capacity handleCount=%zu inUse=%zu creating=%zu",
                        checkedOut.bucket->handleCount,
                        checkedOut.bucket->inUseCount,
                        checkedOut.bucket->creatingCount);
                    checkedOut.bucket->cv.wait_for(bucketLock, WaitPollInterval);
                    continue;
                }
            }

            if (!ReserveGlobalHandleSlot(request))
            {
                std::lock_guard<std::mutex> bucketLock(checkedOut.bucket->mutex);
                if (checkedOut.bucket->creatingCount > 0)
                {
                    --checkedOut.bucket->creatingCount;
                }

                checkedOut.bucket->cv.notify_all();
                checkedOut.status = -2;
                return checkedOut;
            }

            uint64_t bucketGeneration = 0;
            {
                std::lock_guard<std::mutex> bucketLock(checkedOut.bucket->mutex);
                bucketGeneration = checkedOut.bucket->generation;
            }

            std::unique_ptr<PooledConnection> connection = CreateConnection(request, bucketGeneration);
            if (!connection)
            {
                native_logging::Log(native_logging::Level::Error, "Pool", request.requestId, "CreateConnection failed");
                ReleaseReservedHandleSlot();
                std::lock_guard<std::mutex> bucketLock(checkedOut.bucket->mutex);
                if (checkedOut.bucket->creatingCount > 0)
                {
                    --checkedOut.bucket->creatingCount;
                }

                checkedOut.bucket->cv.notify_all();
                checkedOut.status = -1;
                return checkedOut;
            }

            const bool cancelledBeforeReturn = shutdown || request.cancelled.load();
            {
                std::lock_guard<std::mutex> bucketLock(checkedOut.bucket->mutex);
                if (checkedOut.bucket->creatingCount > 0)
                {
                    --checkedOut.bucket->creatingCount;
                }

                ++checkedOut.bucket->handleCount;
                if (cancelledBeforeReturn)
                {
                    checkedOut.bucket->idleConnections.push_back(std::move(connection));
                }
                else
                {
                    ++checkedOut.bucket->inUseCount;
                    checkedOut.connection = std::move(connection);
                }

                checkedOut.bucket->cv.notify_all();
            }

            PromoteReservedHandleSlot();
            native_logging::Logf(
                native_logging::Level::Info,
                "Pool",
                request.requestId,
                "created new connection cancelledBeforeReturn=%d bucketHandleCount=%zu",
                cancelledBeforeReturn ? 1 : 0,
                checkedOut.bucket->handleCount);

            if (cancelledBeforeReturn)
            {
                checkedOut.status = -2;
            }

            return checkedOut;
        }

        checkedOut.status = -2;
        return checkedOut;
    }

    void ReturnConnection(const std::shared_ptr<ConnectionBucket>& bucket, std::unique_ptr<PooledConnection> connection)
    {
        if (!bucket || !connection)
        {
            return;
        }

        connection->api.SetBreak(nullptr);

        bool isStale = false;
        size_t handleCount = 0;
        size_t inUseCount = 0;
        size_t idleCount = 0;
        std::string connectionKey;
        {
            std::lock_guard<std::mutex> bucketLock(bucket->mutex);
            if (bucket->inUseCount > 0)
            {
                --bucket->inUseCount;
            }

            isStale = connection->generation != bucket->generation;
            if (isStale)
            {
                if (bucket->handleCount > 0)
                {
                    --bucket->handleCount;
                }

                bucket->cv.notify_all();
            }
            else
            {
                bucket->idleConnections.push_back(std::move(connection));
                bucket->cv.notify_one();
            }

            handleCount = bucket->handleCount;
            inUseCount = bucket->inUseCount;
            idleCount = bucket->idleConnections.size();
            connectionKey = bucket->connectionKey;
        }

        if (isStale)
        {
            FinalizeConnection(std::move(connection));
            ReleaseLiveHandleSlot();
            native_logging::Logf(
                native_logging::Level::Warning,
                "Pool",
                0,
                "discarded stale returned connection key=%s handleCount=%zu inUse=%zu idle=%zu",
                connectionKey.c_str(),
                handleCount,
                inUseCount,
                idleCount);
            return;
        }

        native_logging::Logf(
            native_logging::Level::Debug,
            "Pool",
            0,
            "returned connection key=%s handleCount=%zu inUse=%zu idle=%zu",
            connectionKey.c_str(),
            handleCount,
            inUseCount,
            idleCount);
    }

    void DiscardConnection(const std::shared_ptr<ConnectionBucket>& bucket, std::unique_ptr<PooledConnection> connection)
    {
        if (!bucket || !connection)
        {
            return;
        }

        // Ensure no stack-backed keepalive callback remains attached while finalizing.
        connection->api.SetBreak(nullptr);

        {
            std::lock_guard<std::mutex> bucketLock(bucket->mutex);
            if (bucket->inUseCount > 0)
            {
                --bucket->inUseCount;
            }

            if (bucket->handleCount > 0)
            {
                --bucket->handleCount;
            }

            bucket->cv.notify_all();
        }

        FinalizeConnection(std::move(connection));
        ReleaseLiveHandleSlot();
        native_logging::Logf(
            native_logging::Level::Warning,
            "Pool",
            0,
            "discarded connection key=%s handleCount=%zu inUse=%zu",
            bucket->connectionKey.c_str(),
            bucket->handleCount,
            bucket->inUseCount);
    }

    int ExecuteRequest(PendingRequest& request)
    {
        CheckedOutConnection checkedOut = CheckoutConnection(request);
        if (checkedOut.status != 0)
        {
            return checkedOut.status;
        }

        if (request.cancelled.load())
        {
            ReturnConnection(checkedOut.bucket, std::move(checkedOut.connection));
            return -2;
        }

        CancellableKeepAlive keepAlive(&request.cancelled);
        checkedOut.connection->api.SetBreak(&keepAlive);
        native_logging::Logf(
            native_logging::Level::Info,
            "Pool",
            request.requestId,
            "api.Run begin command=%s args=%s",
            request.command.c_str(),
            BuildArgsSummary(request.args).c_str());

        // Keep JsonUser (and its callback sink) alive only for the Run call, and ensure
        // its destructor has drained in-flight callbacks before any connection teardown.
        bool discardForRecoverableConnectionFailure = false;
        std::string lastErrorMessage;
        {
            JsonUser ju(request.requestId, request.callback, request.userData, request.progressCallback, request.inputCallback);

            std::vector<char*> argv;
            argv.reserve(request.args.size());
            for (const auto& arg : request.args)
            {
                argv.push_back(const_cast<char*>(arg.c_str()));
            }

            checkedOut.connection->api.SetArgv(static_cast<int>(argv.size()), argv.data());
            checkedOut.connection->api.Run(request.command.c_str(), &ju);
            discardForRecoverableConnectionFailure = ju.SawRecoverableConnectionFailure();
            lastErrorMessage = ju.LastErrorMessage();
        }
        native_logging::Logf(
            native_logging::Level::Info,
            "Pool",
            request.requestId,
            "api.Run end cancelled=%d",
            request.cancelled.load() ? 1 : 0);

        if (request.cancelled.load())
        {
            DiscardConnection(checkedOut.bucket, std::move(checkedOut.connection));
            return -2;
        }

        if (discardForRecoverableConnectionFailure)
        {
            native_logging::Logf(
                native_logging::Level::Warning,
                "Pool",
                request.requestId,
                "discarding connection after recoverable transport failure: %s",
                lastErrorMessage.c_str());
            DiscardConnection(checkedOut.bucket, std::move(checkedOut.connection));
            return 0;
        }

        ReturnConnection(checkedOut.bucket, std::move(checkedOut.connection));
        return 0;
    }

    void ProcessRequests()
    {
        while (true)
        {
            std::unique_ptr<PendingRequest> request;
            {
                std::unique_lock<std::mutex> queueLock(queueMutex);
                queueCv.wait(queueLock, [this] { return shutdown || !requestQueue.empty(); });

                if (shutdown && requestQueue.empty())
                {
                    break;
                }

                if (requestQueue.empty())
                {
                    continue;
                }

                request = std::move(requestQueue.front());
                requestQueue.pop();
            }

            native_logging::Logf(
                native_logging::Level::Info,
                "Pool",
                request->requestId,
                "dequeued request command=%s key=%s",
                request->command.c_str(),
                request->connectionKey.c_str());

            int result = 0;
            try
            {
                if (shutdown || request->cancelled.load())
                {
                    result = -2;
                    SignalCancelled(*request);
                }
                else
                {
                    result = ExecuteRequest(*request);
                    if (result == -2)
                    {
                        SignalCancelled(*request);
                    }
                }
            }
            catch (const std::exception& ex)
            {
                native_logging::Logf(native_logging::Level::Error, "Pool", request->requestId, "ExecuteRequest threw std::exception: %s", ex.what());
                result = -1;
            }
            catch (...)
            {
                native_logging::Log(native_logging::Level::Error, "Pool", request->requestId, "ExecuteRequest threw unknown exception");
                result = -1;
            }

            {
                std::lock_guard<std::mutex> activeLock(activeRequestsMutex);
                activeRequests.erase(request->requestId);
            }

            request->result.set_value(result);
            native_logging::Logf(native_logging::Level::Info, "Pool", request->requestId, "request completed result=%d", result);
        }
    }
};

int EnqueueRequest(P4ConnectionPool* pool, std::unique_ptr<PendingRequest> request)
{
    native_logging::Logf(
        native_logging::Level::Info,
        "Pool",
        request->requestId,
        "enqueue request command=%s key=%s hasProgress=%d hasInput=%d raw=%d",
        request->command.c_str(),
        request->connectionKey.c_str(),
        request->progressCallback != nullptr ? 1 : 0,
        request->inputCallback != nullptr ? 1 : 0,
        request->useRawOutput ? 1 : 0);
    auto future = request->result.get_future();

    {
        std::lock_guard<std::mutex> activeLock(pool->activeRequestsMutex);
        pool->activeRequests[request->requestId] = request.get();
    }

    {
        std::lock_guard<std::mutex> queueLock(pool->queueMutex);
        pool->requestQueue.push(std::move(request));
    }

    pool->queueCv.notify_one();
    return future.get();
}

uint64_t ResolveRequestId(P4ConnectionPool* pool, uint64_t requestId)
{
    if (requestId == 0)
    {
        return pool->nextRequestId++;
    }

    return requestId;
}
}

P4PoolHandle p4_pool_create_impl()
{
    try
    {
        return new P4ConnectionPool();
    }
    catch (...)
    {
        return nullptr;
    }
}

int
p4_pool_run_async_ex_impl(P4PoolHandle poolHandle,
                          const char* port, const char* user, const char* client, const char* password,
                          const char* cmd, int argc, const char* const* argv,
                          P4OutputCb cb, void* userData, uint64_t requestId)
{
    if (!poolHandle || !cmd || !cb)
    {
        return -1;
    }

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    auto request = std::make_unique<PendingRequest>(
        ResolveRequestId(pool, requestId),
        port ? port : "",
        user ? user : "",
        client ? client : "",
        password ? password : "",
        cmd,
        BuildArgs(argc, argv),
        cb,
        userData,
        false);

    return EnqueueRequest(pool, std::move(request));
}

int
p4_pool_run_async_with_progress_ex_impl(P4PoolHandle poolHandle,
                                        const char* port, const char* user, const char* client, const char* password,
                                        const char* cmd, int argc, const char* const* argv,
                                        P4OutputCb cb, P4ProgressCb progressCb, void* userData, uint64_t requestId)
{
    if (!poolHandle || !cmd || !cb)
    {
        return -1;
    }

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    auto request = std::make_unique<PendingRequest>(
        ResolveRequestId(pool, requestId),
        port ? port : "",
        user ? user : "",
        client ? client : "",
        password ? password : "",
        cmd,
        BuildArgs(argc, argv),
        cb,
        userData,
        false,
        progressCb);

    return EnqueueRequest(pool, std::move(request));
}

int
p4_pool_run_raw_async_ex_impl(P4PoolHandle poolHandle,
                              const char* port, const char* user, const char* client, const char* password,
                              const char* cmd, int argc, const char* const* argv,
                              P4OutputCb cb, void* userData, uint64_t requestId)
{
    if (!poolHandle || !cmd || !cb)
    {
        return -1;
    }

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    auto request = std::make_unique<PendingRequest>(
        ResolveRequestId(pool, requestId),
        port ? port : "",
        user ? user : "",
        client ? client : "",
        password ? password : "",
        cmd,
        BuildArgs(argc, argv),
        cb,
        userData,
        true);

    return EnqueueRequest(pool, std::move(request));
}

int
p4_pool_run_with_input_async_ex_impl(P4PoolHandle poolHandle,
                                     const char* port, const char* user, const char* client, const char* password,
                                     const char* cmd, int argc, const char* const* argv,
                                     P4OutputCb cb, P4InputCb inputCb, void* userData, uint64_t requestId)
{
    if (!poolHandle || !cmd || !cb)
    {
        return -1;
    }

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    auto request = std::make_unique<PendingRequest>(
        ResolveRequestId(pool, requestId),
        port ? port : "",
        user ? user : "",
        client ? client : "",
        password ? password : "",
        cmd,
        BuildArgs(argc, argv),
        cb,
        userData,
        false,
        nullptr,
        inputCb);

    return EnqueueRequest(pool, std::move(request));
}

int p4_pool_cancel_impl(P4PoolHandle poolHandle, uint64_t requestId)
{
    if (!poolHandle)
    {
        return -1;
    }

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    std::lock_guard<std::mutex> activeLock(pool->activeRequestsMutex);
    auto it = pool->activeRequests.find(requestId);
    if (it == pool->activeRequests.end())
    {
        native_logging::Logf(native_logging::Level::Warning, "Pool", requestId, "cancel requested but request not found");
        return -1;
    }

    it->second->cancelled = true;
    native_logging::Log(native_logging::Level::Warning, "Pool", requestId, "cancel flag set");
    return 0;
}

int p4_pool_drop_connection_impl(P4PoolHandle poolHandle, const char* port, const char* user, const char* client)
{
    if (!poolHandle || !port || !user || !client)
    {
        return -1;
    }

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    return pool->DropConnection(port, user, client);
}

void p4_pool_destroy_impl(P4PoolHandle poolHandle)
{
    if (!poolHandle)
    {
        return;
    }

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    delete pool;
}
