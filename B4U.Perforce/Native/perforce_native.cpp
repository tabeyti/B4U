#ifdef _WIN32
    #define DLL_EXPORT __declspec(dllexport)
#else
    #define DLL_EXPORT __attribute__((visibility("default")))
#endif

#include "p4/clientapi.h"
#include "p4/error.h"
#include "p4/strtable.h"
#include "p4/msgclient.h"
#include "p4/i18napi.h"
#include "p4/p4libs.h"
#include "p4/diff.h"
#include "p4/hostenv.h"
#include "p4/ticket.h"

#include <string>
#include <mutex>
#include <memory>
#include <cstdlib>
#include <cstdio>
#include <cstring>
#include <unordered_map>
#include <queue>
#include <thread>
#include <condition_variable>
#include <future>
#include <atomic>

/* ------------------------------------------------------------------ */
/* Put the callback typedefs up here so JsonUser can see them         */
typedef void (*P4OutputCb)(const char* utf8Json, void* userData);
typedef void (*P4InputCb)(char* buffer, int maxLen, void* userData);

/* ------------------------------------------------------------------ */
/* Helper: escape to JSON                                             */
static void json_escape(const char* src, std::string& out)
{
    for (const unsigned char* p = (const unsigned char*)src; *p; ++p)
    {
        switch (*p)
        {
        case '\"': out += "\\\""; break;
        case '\\': out += "\\\\"; break;
        case '\b': out += "\\b";  break;
        case '\f': out += "\\f";  break;
        case '\n': out += "\\n";  break;
        case '\r': out += "\\r";  break;
        case '\t': out += "\\t";  break;
        default:
            if (*p < 0x20)
            {
                char buf[7];
                std::snprintf(buf, sizeof(buf), "\\u%04x", *p);
                out += buf;
            }
            else out += (char)*p;
        }
    }
}

/* ------------------------------------------------------------------ */
/* ClientUser that streams JSON                                       */
class JsonUser : public ClientUser
{
    P4OutputCb  _cb;
    P4InputCb   _inputCb;
    void*       _ud;
    std::string _buf;

    void Send()
    {
        _cb(_buf.c_str(), _ud);
        _buf.clear();
    }

    /* -- helpers ---------------------------------------------------- */
    void AddEsc(const char* key, const char* val)
    {
        _buf += '"'; _buf += key; _buf += "\":\"";
        json_escape(val, _buf);
        _buf += "\",";
    }
    void AddEsc(const char* key, char level)
    {
        _buf += '"'; _buf += key; _buf += "\":\"";
        _buf += level; _buf += "\",";
    }

public:
    JsonUser(P4OutputCb cb, void* ud, P4InputCb inputCb = nullptr)
        : _cb(cb), _ud(ud), _inputCb(inputCb) { _buf.reserve(256); SetQuiet(); }

    static void json_escape_len(const char* src, int len, std::string& out) {
        for (int i = 0; i < len; ++i) {
            unsigned char c = (unsigned char)src[i];
            switch (c) {
            case '\"': out += "\\\""; break;
            case '\\': out += "\\\\"; break;
            case '\b': out += "\\b";  break;
            case '\f': out += "\\f";  break;
            case '\n': out += "\\n";  break;
            case '\r': out += "\\r";  break;
            case '\t': out += "\\t";  break;
            default:
                if (c < 0x20) { char buf[7]; std::snprintf(buf, sizeof(buf), "\\u%04x", c); out += buf; }
                else out += (char)c;
            }
        }
    }

    /* ------------ Perforce callbacks -------------------------------- */

    void OutputInfo(char level, const char* data) override
    {
        _buf = '{';
        AddEsc("code", "info");
        AddEsc("level", level);
        AddEsc("data", data);
        _buf.back() = '}';                 // replace trailing comma
        Send();
    }

    void OutputText(const char* data, int length) override
    {
        _buf = '{';
        AddEsc("code", "text");
        _buf += "\"data\":\"";
        json_escape_len(data, length, _buf);
        _buf += "\"}";
        Send();
    }

    void OutputStat(StrDict* list) override
    {
        _buf = R"({"code":"stat","data":{)";
        StrRef  var, val;
        int     i = 0;
        while (list->GetVar(i++, var, val))
        {
            _buf += '"'; json_escape(var.Text(), _buf); _buf += "\":\"";
            json_escape(val.Text(), _buf); _buf += "\",";
        }
        if (_buf.back() == ',') _buf.back() = '}';
        _buf += "}";
        Send();
    }

    // In your JsonUser : public ClientUser
    void Diff(FileSys* f1, FileSys* f2, int /*doPage*/, char* diffFlags, Error* e) override
    {
        // Defensive: pointers must be valid
        if (!f1 || !f2) {
            _buf = "{\"code\":\"text\",\"data\":\"(diff skipped: null FileSys)\"}";
            Send();
            return;
        }

        // If either side is non-textual, mimic CLI: say they differ and bail (no Compare())
        if (!f1->IsTextual() || !f2->IsTextual()) {
            _buf = "{\"code\":\"text\",\"data\":\"(... files differ ...)\"}";
            Send();
            return;
        }

        ::Diff d;
        // IMPORTANT: Diff::SetInput stores a pointer to DiffFlags internally.
        // Do NOT pass a temporary. Keep flags alive for the lifetime of d.
        DiffFlags flags(diffFlags ? diffFlags : "");
        // Inputs already validated above
        d.SetInput(f1, f2, flags, e);
        if (e->Test()) { HandleError(e); return; }

        // Use CRT temp file to avoid FileSys temp issues on some platforms
        FILE* tmpFile = nullptr;
        #if defined(_MSC_VER)
            if (tmpfile_s(&tmpFile) != 0 || !tmpFile) {
                e->Set(MsgClient::Fatal) << "Failed to create CRT temporary file for diff output";
                HandleError(e);
                return;
            }
        #else
            tmpFile = std::tmpfile();
            if (!tmpFile) {
                e->Set(MsgClient::Fatal) << "Failed to create CRT temporary file for diff output";
                HandleError(e);
                return;
            }
        #endif

        d.SetOutput(tmpFile);
        if (!e->Test())
            d.DiffWithFlags(flags);
        d.CloseOutput(e);

        if (!e->Test()) {
            std::fflush(tmpFile);
            std::rewind(tmpFile);
            char buf[4096];
            while (std::fgets(buf, sizeof(buf), tmpFile)) {
                _buf.clear();
                _buf += "{\"code\":\"text\",\"data\":\"";
                json_escape_len(buf, (int)std::strlen(buf), _buf);
                _buf += "\"}";
                Send();
            }
        }

        if (tmpFile) std::fclose(tmpFile);

        if (e->Test()) {
            // make sure your class already has a proper error path
            HandleError(e);
        }
    }

    // Override 6-arg Diff as well to avoid base class invoking pagers or temps
    void Diff(FileSys* f1, FileSys* f2, FileSys* fout, int /*doPage*/, char* diffFlags, Error* e) override
    {
        // Defensive: pointers must be valid
        if (!f1 || !f2) 
        {
            _buf = "{\"code\":\"text\",\"data\":\"(diff skipped: null FileSys)\"}";
            Send();
            return;
        }

        // If either side is non-textual, mimic CLI: say they differ and bail (no Compare())
        if (!f1->IsTextual() || !f2->IsTextual()) 
        {
            _buf = "{\"code\":\"text\",\"data\":\"(... files differ ...)\"}";
            Send();
            return;
        }

        ::Diff d;
        DiffFlags flags(diffFlags ? diffFlags : "");
        if (!f1 || !f2) { e->Set(MsgClient::Fatal) << "Invalid FileSys pointers in Diff"; HandleError(e); return; }
        d.SetInput(f1, f2, flags, e);
        if (e->Test()) { HandleError(e); return; }

        // Use CRT temp file and stream results; do not rely on fout name
        FILE* tmpFile = nullptr;
        #if defined(_MSC_VER)
            if (tmpfile_s(&tmpFile) != 0 || !tmpFile) 
            {
                e->Set(MsgClient::Fatal) << "Failed to create CRT temporary file for diff output";
                HandleError(e);
                return;
            }
        #else
            tmpFile = std::tmpfile();
            if (!tmpFile) 
            {
                e->Set(MsgClient::Fatal) << "Failed to create CRT temporary file for diff output";
                HandleError(e);
                return;
            }
        #endif

        d.SetOutput(tmpFile);
        if (!e->Test()) { d.DiffWithFlags(flags); }
        d.CloseOutput(e);

        if (!e->Test()) 
        {
            std::fflush(tmpFile);
            std::rewind(tmpFile);
            char buf[4096];
            while (std::fgets(buf, sizeof(buf), tmpFile)) 
            {
                _buf.clear();
                _buf += "{\\\"code\\\":\\\"text\\\",\\\"data\\\":\\\"";
                json_escape_len(buf, (int)std::strlen(buf), _buf);
                _buf += "\\\"}";
                Send();
            }
        }

        if (tmpFile) { std::fclose(tmpFile); }

        if (e->Test()) { HandleError(e); }
    }

    void HandleError(Error* e) override
    {
        StrBuf msg; e->Fmt(&msg, EF_PLAIN);
        _buf = '{';
        AddEsc("code", "error");
        AddEsc("severity", std::to_string(e->GetSeverity()).c_str());
        AddEsc("generic", std::to_string(e->GetGeneric()).c_str());
        AddEsc("data", msg.Text());
        _buf.back() = '}';
        Send();
    }

    void Prompt(const StrPtr& msg, StrBuf& response, int noEcho, Error* e) override
    {
        // If we have an input callback, use it to supply the response directly (e.g., for p4 login)
        if (_inputCb)
        {
            const int maxInputLen = 4096;
            char inputBuffer[maxInputLen];
            std::memset(inputBuffer, 0, maxInputLen);

            _inputCb(inputBuffer, maxInputLen, _ud);

            // Provide the input to Perforce
            response.Set(inputBuffer);
            return;
        }

        // Otherwise, notify managed side and fail to avoid hanging
        _buf = '{';
        AddEsc("code", "prompt");
        AddEsc("message", msg.Text());
        AddEsc("noEcho", noEcho ? "true" : "false");
        _buf.back() = '}';
        Send();

        // Set error to indicate interactive input required but not available
        e->Set(MsgClient::Fatal) << "Authentication required";
    }

    void InputData(StrBuf* response, Error* e) override
    {
        // If we have an input callback, use it to get data from C# layer
        if (_inputCb && response)
        {
            // Allocate a buffer for the input
            const int maxInputLen = 4096;
            char inputBuffer[maxInputLen];
            std::memset(inputBuffer, 0, maxInputLen);

            // Call C# to provide input (e.g., password for p4 login)
            _inputCb(inputBuffer, maxInputLen, _ud);

            // Set the response buffer
            response->Set(inputBuffer);
        }
        else
        {
            // No input callback available - send notification and error
            _buf = '{';
            AddEsc("code", "input");
            AddEsc("data", "Input data requested but no callback available");
            _buf.back() = '}';
            Send();

            // Set error to prevent hanging
            e->Set(MsgClient::Fatal) << "Interactive input not supported";
        }
    }
};

/* ------------------------------------------------------------------ */
/* KeepAlive subclass for cancellation support                        */
/* Called every 0.5 seconds during command execution via SetBreak()   */
class CancellableKeepAlive : public KeepAlive
{
    std::atomic<bool>* _cancelFlag;
public:
    CancellableKeepAlive(std::atomic<bool>* cancelFlag) : _cancelFlag(cancelFlag) {}

    int IsAlive() override
    {
        // Return 0 to terminate connection, 1 to continue
        if (_cancelFlag && _cancelFlag->load())
        {
            return 0;  // Cancel requested - terminate
        }
        return 1;  // Continue processing
    }
};

/* ------------------------------------------------------------------ */
/* Forward declarations for pool structures                           */
struct PendingRequest;
struct P4ConnectionPool;

/* ------------------------------------------------------------------ */
/* Opaque context for single connection (backward compatibility)     */
struct P4ClientCtx
{
    ClientApi api;
    Error     initErr;
    std::mutex runMtx;
};

/* ------------------------------------------------------------------ */
/* Connection pool structures for multi-connection support           */
struct P4Connection
{
    ClientApi api;
    Error initErr;
    std::mutex runMtx;
    std::string connectionKey;
    bool isInitialized = false;
    bool isTagged = true;  // true for tagged protocol, false for raw text

    P4Connection(const std::string& key, bool tagged = true)
        : connectionKey(key), isTagged(tagged) {}
};

struct PendingRequest
{
    uint64_t requestId;  // Unique ID for cancellation lookup
    std::string connectionKey;  // "port:user:client" or "port:user:client:raw"
    std::string port;
    std::string user;
    std::string client;
    std::string password;
    std::string command;
    std::vector<std::string> args;
    P4OutputCb callback;
    P4InputCb inputCallback;  // optional callback for InputData (e.g., p4 login)
    void* userData;
    std::promise<int> result;
    bool useRawOutput = false;  // true to get untagged raw text output
    std::atomic<bool> cancelled{false};  // Cancellation flag checked by KeepAlive

    PendingRequest(uint64_t id, const std::string& p, const std::string& u, const std::string& c,
                   const std::string& pass, const std::string& cmd,
                   const std::vector<std::string>& a, P4OutputCb cb, void* ud, bool raw = false,
                   P4InputCb inputCb = nullptr)
        : requestId(id), port(p), user(u), client(c), password(pass), command(cmd), args(a),
          callback(cb), userData(ud), useRawOutput(raw), inputCallback(inputCb)
    {
        connectionKey = p + ":" + u + ":" + c;
        if (raw) connectionKey += ":raw";  // separate key for raw connections
    }
};

struct P4ConnectionPool
{
    std::unordered_map<std::string, std::unique_ptr<P4Connection>> connections;
    std::mutex poolMutex;
    std::condition_variable cv;
    std::queue<std::unique_ptr<PendingRequest>> requestQueue;
    std::thread workerThread;
    std::atomic<bool> shutdown{false};
    
    // For cancellation support
    std::atomic<uint64_t> nextRequestId{1};
    std::unordered_map<uint64_t, PendingRequest*> activeRequests;
    std::mutex activeRequestsMutex;

    P4ConnectionPool()
    {
        workerThread = std::thread(&P4ConnectionPool::ProcessRequests, this);
    }

    ~P4ConnectionPool()
    {
        shutdown = true;
        cv.notify_all();
        if (workerThread.joinable()) {
            workerThread.join();
        }

        // Clean up connections
        for (auto& [key, conn] : connections) 
        {
            if (conn && conn->isInitialized) 
            {
                Error e;
                conn->api.Final(&e);
            }
        }
    }

    void ProcessRequests()
    {
        while (!shutdown) 
        {
            std::unique_lock<std::mutex> lock(poolMutex);
            cv.wait(lock, [this] { return !requestQueue.empty() || shutdown; });

            if (shutdown) break;

            auto request = std::move(requestQueue.front());
            requestQueue.pop();
            lock.unlock();

            // Check if cancelled before execution
            if (request->cancelled.load())
            {
                // Remove from active requests
                {
                    std::lock_guard<std::mutex> alock(activeRequestsMutex);
                    activeRequests.erase(request->requestId);
                }
                
                // Signal cancellation to managed layer
                std::string cancelJson = R"({"code":"error","severity":"3","data":"Command cancelled by user"})";
                request->callback(cancelJson.c_str(), request->userData);
                request->result.set_value(-2);  // Special code for cancelled
                continue;
            }

            int result = ExecuteRequest(*request);
            
            // Remove from active requests after completion
            {
                std::lock_guard<std::mutex> alock(activeRequestsMutex);
                activeRequests.erase(request->requestId);
            }
            
            request->result.set_value(result);
        }
    }

    int ExecuteRequest(PendingRequest& request)
    {
        std::lock_guard<std::mutex> poolLock(poolMutex);

        // Get or create connection
        auto it = connections.find(request.connectionKey);
        if (it == connections.end()) 
        {
            auto conn = std::make_unique<P4Connection>(request.connectionKey, !request.useRawOutput);

            // Initialize P4 libraries once per process
            P4Libraries::Initialize(P4LIBRARIES_INIT_ALL, &conn->initErr);
            if (conn->initErr.Test()) 
            {
                return -1;
            }

            // Configure connection
            if (!request.port.empty()) conn->api.SetPort(request.port.c_str());
            if (!request.user.empty()) conn->api.SetUser(request.user.c_str());
            if (!request.client.empty()) conn->api.SetClient(request.client.c_str());
            if (!request.password.empty()) conn->api.SetPassword(request.password.c_str());

            // Set protocol based on whether we want raw output
            if (!request.useRawOutput) 
            {
                conn->api.SetProtocol("tag");  // Tagged for structured JSON
            }
            // For raw output, don't set protocol - uses default untagged mode

            conn->api.Init(&conn->initErr);

            if (conn->initErr.Test()) { return -1; }

            conn->isInitialized = true;
            it = connections.emplace(request.connectionKey, std::move(conn)).first;
        }

        auto& connection = it->second;
        bool dropConnectionAfterUnlock = false;

        {
            // Execute command with connection-specific lock.
            std::lock_guard<std::mutex> connLock(connection->runMtx);

            // Set up cancellation callback - called every 0.5 seconds during command execution
            CancellableKeepAlive keepAlive(&request.cancelled);
            connection->api.SetBreak(&keepAlive);

            JsonUser ju(request.callback, request.userData, request.inputCallback);

            // Convert args to char* array
            std::vector<char*> argv;
            for (const auto& arg : request.args) {
                argv.push_back(const_cast<char*>(arg.c_str()));
            }

            connection->api.SetArgv(static_cast<int>(argv.size()), argv.data());
            connection->api.Run(request.command.c_str(), &ju);

            // Check if command was cancelled during execution.
            // Mark for removal here, but defer erase until after connLock scope exits to avoid
            // destroying the connection mutex while still locked.
            if (request.cancelled.load())
            {
                Error finalErr;
                connection->api.Final(&finalErr);
                connection->isInitialized = false;
                dropConnectionAfterUnlock = true;
            }
        }

        if (dropConnectionAfterUnlock)
        {
            connections.erase(request.connectionKey);
            return -2;  // Cancelled
        }

        return 0;
    }
};

/* ------------------------------------------------------------------ */
/* C linkage section                                                  */
extern "C" {

typedef void* P4Handle;                /* opaque handle for callers   */
typedef void* B4UoolHandle;            /* opaque handle for connection pool */

static char*
alloc_copied_cstr(const std::string& message)
{
    char* output = static_cast<char*>(std::malloc(message.size() + 1));
    if (output)
    {
        std::memcpy(output, message.c_str(), message.size() + 1);
    }
    return output;
}

static void
set_err(char** errOut, const std::string& message)
{
    if (!errOut)
    {
        return;
    }

    *errOut = alloc_copied_cstr(message);
}

/* -------- p4_free_string ---------------------------------------------- */
DLL_EXPORT void
p4_free_string(char* ptr)
{
    if (ptr) std::free(ptr);
}

/* -------- p4_get_ticket ----------------------------------------------- */
DLL_EXPORT int
p4_get_ticket(const char* port, const char* user, const char* ticketFilePath,
              char** ticketOut, char** errOut)
{
    if (!ticketOut || !errOut)
    {
        return -1;
    }

    *ticketOut = nullptr;
    *errOut = nullptr;

    if (!port || !*port || !user || !*user)
    {
        set_err(errOut, "port and user are required");
        return -1;
    }

    Error e;
    StrBuf ticketPath;

    if (ticketFilePath && *ticketFilePath)
    {
        ticketPath.Set(ticketFilePath);
    }
    else
    {
        HostEnv env;
        if (!env.GetTicketFile(ticketPath))
        {
            set_err(errOut, "unable to resolve ticket file via HostEnv::GetTicketFile");
            return -1;
        }
    }

    Ticket ticketReader(&ticketPath);
    StrRef portRef(port);
    StrRef userRef(user);
    char* ticket = ticketReader.GetTicket(portRef, userRef);
    if (!ticket || !*ticket)
    {
        std::string lookupMessage = "no matching ticket found for port='";
        lookupMessage += port;
        lookupMessage += "' user='";
        lookupMessage += user;
        lookupMessage += "' ticketFile='";
        lookupMessage += ticketPath.Text() ? ticketPath.Text() : "<unknown>";
        lookupMessage += "'";
        set_err(errOut, lookupMessage);
        return -1;
    }

    size_t len = std::strlen(ticket);
    *ticketOut = static_cast<char*>(std::malloc(len + 1));
    if (!*ticketOut)
    {
        set_err(errOut, "failed to allocate ticket buffer");
        return -1;
    }

    std::memcpy(*ticketOut, ticket, len + 1);
    return 0;
}

/* -------- p4_open ----------------------------------------------------- */
DLL_EXPORT P4Handle
p4_open(const char* port, const char* user,
        const char* client, const char* passwd, char** errOut)
{
    auto ctx = std::make_unique<P4ClientCtx>();

    /* initialise p4api libraries once per process */
    P4Libraries::Initialize(P4LIBRARIES_INIT_ALL, &ctx->initErr);
    if (ctx->initErr.Test()) goto fail;

    if (port)   { ctx->api.SetPort(port); }
    if (user)   { ctx->api.SetUser(user); }
    if (client) { ctx->api.SetClient(client); }
    if (passwd) { ctx->api.SetPassword(passwd); }

    ctx->api.SetProtocol("tag");

    ctx->api.Init(&ctx->initErr);
fail:
    if (ctx->initErr.Test())
    {
        StrBuf buf; ctx->initErr.Fmt(&buf, EF_PLAIN);
        *errOut = (char*)std::malloc(buf.Length()+1);
        std::memcpy(*errOut, buf.Text(), buf.Length()+1);
        return nullptr;
    }
    return ctx.release();
}

/* -------- p4_run ------------------------------------------------------ */
DLL_EXPORT int
p4_run(P4Handle h, const char* cmd, int argc,
       const char* const* argv, P4OutputCb cb, void* ud)
{
    if (!h || !cmd || !cb) return -1;
    auto* ctx = static_cast<P4ClientCtx*>(h);

    std::lock_guard<std::mutex> _{ctx->runMtx};

    JsonUser ju(cb, ud);
    ctx->api.SetArgv(argc, const_cast<char* const*>(argv));
    ctx->api.Run(cmd, &ju);
    return 0;                           /* errors already streamed */
}

/* -------- p4_close ---------------------------------------------------- */
DLL_EXPORT void
p4_close(P4Handle h)
{
    if (!h) return;
    auto* ctx = static_cast<P4ClientCtx*>(h);
    Error e;
    ctx->api.Final(&e);
    P4Libraries::Shutdown(P4LIBRARIES_INIT_ALL, &e);
    delete ctx;
}

/* -------- Connection Pool API ---------------------------------------- */

/* Forward declarations for extended functions */
DLL_EXPORT int p4_pool_run_async_ex(B4UoolHandle, const char*, const char*, const char*, const char*,
                                     const char*, int, const char* const*, P4OutputCb, void*, uint64_t);
DLL_EXPORT int p4_pool_run_raw_async_ex(B4UoolHandle, const char*, const char*, const char*, const char*,
                                         const char*, int, const char* const*, P4OutputCb, void*, uint64_t);
DLL_EXPORT int p4_pool_run_with_input_async_ex(B4UoolHandle, const char*, const char*, const char*, const char*,
                                                const char*, int, const char* const*, P4OutputCb, P4InputCb, void*, uint64_t);

/* -------- p4_pool_create --------------------------------------------- */
DLL_EXPORT B4UoolHandle
p4_pool_create()
{
    try {
        return new P4ConnectionPool();
    } catch (...) {
        return nullptr;
    }
}

/* -------- p4_pool_run_async ------------------------------------------ */
DLL_EXPORT int
p4_pool_run_async(B4UoolHandle poolHandle,
                  const char* port, const char* user, const char* client, const char* password,
                  const char* cmd, int argc, const char* const* argv,
                  P4OutputCb cb, void* userData)
{
    return p4_pool_run_async_ex(poolHandle, port, user, client, password,
                                 cmd, argc, argv, cb, userData, 0);
}

/* -------- p4_pool_run_async_ex --------------------------------------- */
/* Extended version that accepts caller-provided request ID for cancellation support */
DLL_EXPORT int
p4_pool_run_async_ex(B4UoolHandle poolHandle,
                     const char* port, const char* user, const char* client, const char* password,
                     const char* cmd, int argc, const char* const* argv,
                     P4OutputCb cb, void* userData, uint64_t requestId)
{
    if (!poolHandle || !cmd || !cb) return -1;

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);

    // Use caller-provided request ID (0 means no cancellation tracking)
    if (requestId == 0) {
        requestId = pool->nextRequestId++;
    }

    // Convert argv to vector
    std::vector<std::string> args;
    for (int i = 0; i < argc; ++i) {
        args.emplace_back(argv[i]);
    }

    // Create request (tagged output)
    auto request = std::make_unique<PendingRequest>(
        requestId,
        port ? port : "",
        user ? user : "",
        client ? client : "",
        password ? password : "",
        cmd,
        args,
        cb,
        userData,
        false  // useRawOutput = false for tagged
    );

    auto future = request->result.get_future();

    // Track in active requests for cancellation
    {
        std::lock_guard<std::mutex> alock(pool->activeRequestsMutex);
        pool->activeRequests[requestId] = request.get();
    }

    // Queue request
    {
        std::lock_guard<std::mutex> lock(pool->poolMutex);
        pool->requestQueue.push(std::move(request));
    }
    pool->cv.notify_one();

    // Wait for completion (blocking call)
    return future.get();
}

/* -------- p4_pool_run_raw_async -------------------------------------- */
DLL_EXPORT int
p4_pool_run_raw_async(B4UoolHandle poolHandle,
                      const char* port, const char* user, const char* client, const char* password,
                      const char* cmd, int argc, const char* const* argv,
                      P4OutputCb cb, void* userData)
{
    return p4_pool_run_raw_async_ex(poolHandle, port, user, client, password,
                                     cmd, argc, argv, cb, userData, 0);
}

/* -------- p4_pool_run_raw_async_ex ----------------------------------- */
/* Extended version that accepts caller-provided request ID for cancellation support */
DLL_EXPORT int
p4_pool_run_raw_async_ex(B4UoolHandle poolHandle,
                         const char* port, const char* user, const char* client, const char* password,
                         const char* cmd, int argc, const char* const* argv,
                         P4OutputCb cb, void* userData, uint64_t requestId)
{
    if (!poolHandle || !cmd || !cb) return -1;

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);

    // Use caller-provided request ID (0 means no cancellation tracking)
    if (requestId == 0) {
        requestId = pool->nextRequestId++;
    }

    // Convert argv to vector
    std::vector<std::string> args;
    for (int i = 0; i < argc; ++i) {
        args.emplace_back(argv[i]);
    }

    // Create request (raw text output)
    auto request = std::make_unique<PendingRequest>(
        requestId,
        port ? port : "",
        user ? user : "",
        client ? client : "",
        password ? password : "",
        cmd,
        args,
        cb,
        userData,
        true  // useRawOutput = true for untagged
    );

    auto future = request->result.get_future();

    // Track in active requests for cancellation
    {
        std::lock_guard<std::mutex> alock(pool->activeRequestsMutex);
        pool->activeRequests[requestId] = request.get();
    }

    // Queue request
    {
        std::lock_guard<std::mutex> lock(pool->poolMutex);
        pool->requestQueue.push(std::move(request));
    }
    pool->cv.notify_one();

    // Wait for completion (blocking call)
    return future.get();
}

/* -------- p4_pool_run_with_input_async ------------------------------ */
DLL_EXPORT int
p4_pool_run_with_input_async(B4UoolHandle poolHandle,
                             const char* port, const char* user, const char* client, const char* password,
                             const char* cmd, int argc, const char* const* argv,
                             P4OutputCb cb, P4InputCb inputCb, void* userData)
{
    return p4_pool_run_with_input_async_ex(poolHandle, port, user, client, password,
                                            cmd, argc, argv, cb, inputCb, userData, 0);
}

/* -------- p4_pool_run_with_input_async_ex ---------------------------- */
/* Extended version that accepts caller-provided request ID for cancellation support */
DLL_EXPORT int
p4_pool_run_with_input_async_ex(B4UoolHandle poolHandle,
                                const char* port, const char* user, const char* client, const char* password,
                                const char* cmd, int argc, const char* const* argv,
                                P4OutputCb cb, P4InputCb inputCb, void* userData, uint64_t requestId)
{
    if (!poolHandle || !cmd || !cb) return -1;

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);

    // Use caller-provided request ID (0 means no cancellation tracking)
    if (requestId == 0) {
        requestId = pool->nextRequestId++;
    }

    // Convert argv to vector
    std::vector<std::string> args;
    for (int i = 0; i < argc; ++i) {
        args.emplace_back(argv[i]);
    }

    // Create request with input callback support (tagged output)
    auto request = std::make_unique<PendingRequest>(
        requestId,
        port ? port : "",
        user ? user : "",
        client ? client : "",
        password ? password : "",
        cmd,
        args,
        cb,
        userData,
        false,  // useRawOutput = false for tagged
        inputCb // input callback for commands like 'login'
    );

    auto future = request->result.get_future();

    // Track in active requests for cancellation
    {
        std::lock_guard<std::mutex> alock(pool->activeRequestsMutex);
        pool->activeRequests[requestId] = request.get();
    }

    // Queue request
    {
        std::lock_guard<std::mutex> lock(pool->poolMutex);
        pool->requestQueue.push(std::move(request));
    }
    pool->cv.notify_one();

    // Wait for completion (blocking call)
    return future.get();
}

/* -------- p4_pool_cancel --------------------------------------------- */
/* Request cancellation of a running or queued command                  */
DLL_EXPORT int
p4_pool_cancel(B4UoolHandle poolHandle, uint64_t requestId)
{
    if (!poolHandle) return -1;

    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);

    std::lock_guard<std::mutex> lock(pool->activeRequestsMutex);
    auto it = pool->activeRequests.find(requestId);
    if (it == pool->activeRequests.end())
    {
        return -1;  // Request not found or already completed
    }

    // Set cancellation flag - will be checked by KeepAlive callback
    it->second->cancelled = true;
    return 0;  // Cancellation requested
}

/* -------- p4_pool_destroy -------------------------------------------- */
DLL_EXPORT void
p4_pool_destroy(B4UoolHandle poolHandle)
{
    if (!poolHandle) return;
    auto* pool = static_cast<P4ConnectionPool*>(poolHandle);
    delete pool;
}

} /* extern "C" */
