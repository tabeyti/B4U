#include "json_user.h"
#include "native_logging.h"

#include <algorithm>
#include <cctype>

namespace
{
bool ContainsOrdinalIgnoreCase(const std::string& text, const char* value)
{
    std::string loweredText = text;
    std::transform(
        loweredText.begin(),
        loweredText.end(),
        loweredText.begin(),
        [](unsigned char ch) { return static_cast<char>(std::tolower(ch)); });

    std::string loweredValue = value;
    std::transform(
        loweredValue.begin(),
        loweredValue.end(),
        loweredValue.begin(),
        [](unsigned char ch) { return static_cast<char>(std::tolower(ch)); });

    return loweredText.find(loweredValue) != std::string::npos;
}

bool IsRecoverableConnectionFailure(const std::string& message)
{
    return ContainsOrdinalIgnoreCase(message, "TCP send failed")
        || ContainsOrdinalIgnoreCase(message, "WSAECONNRESET")
        || ContainsOrdinalIgnoreCase(message, "connection reset")
        || ContainsOrdinalIgnoreCase(message, "forcibly closed by the remote host");
}
}

void
JsonProgress::Emit(bool done, int fail)
{
    if (!_sink)
    {
        return;
    }

    native_logging::Logf(
        native_logging::Level::Debug,
        "JsonProgress",
        _requestId,
        "emit type=%d units=%d current=%ld total=%ld fileSize=%lld done=%d fail=%d desc=%s",
        _progressType,
        _units,
        _current,
        _total,
        _fileSize,
        done ? 1 : 0,
        fail,
        _description.c_str());

    std::string buf;
    buf.reserve(256);
    buf += R"({"code":"progress","data":{)";
    buf += R"("type":)";
    buf += std::to_string(_progressType);
    buf += R"(,"units":)";
    buf += std::to_string(_units);
    buf += R"(,"total":)";
    buf += std::to_string(_total);
    buf += R"(,"current":)";
    buf += std::to_string(_current);
    buf += R"(,"fileSize":)";
    buf += std::to_string(_fileSize);
    buf += R"(,"done":)";
    buf += done ? "true" : "false";
    buf += R"(,"fail":)";
    buf += std::to_string(fail);
    buf += R"(,"description":")";
    json_escape(_description.c_str(), buf);
    buf += "\"}}";
    _sink->InvokeProgress(buf.c_str());
}

JsonProgress::JsonProgress(uint64_t requestId, int progressType, std::shared_ptr<CallbackSink> sink, long long fileSize)
    : _sink(std::move(sink)), _requestId(requestId), _progressType(progressType), _fileSize(fileSize)
{
}

void JsonProgress::Description(const StrPtr* desc, int units)
{
    _units = units;
    _description = desc ? desc->Text() : "";
    Emit();
}

void JsonProgress::Total(long total)
{
    _total = total;
    Emit();
}

int JsonProgress::Update(long current)
{
    _current = current;
    Emit();
    return 0;
}

void JsonProgress::Done(int fail)
{
    Emit(true, fail);
}

void JsonUser::Send()
{
    _sink->InvokeOutput(_buf.c_str());
    _buf.clear();
}

void JsonUser::AddEsc(const char* key, const char* val)
{
    _buf += '"';
    _buf += key;
    _buf += "\":\"";
    json_escape(val, _buf);
    _buf += "\",";
}

void JsonUser::AddEsc(const char* key, char level)
{
    _buf += '"';
    _buf += key;
    _buf += "\":\"";
    _buf += level;
    _buf += "\",";
}

CallbackSink::CallbackSink(uint64_t requestId, P4OutputCb outputCb, P4ProgressCb progressCb, P4InputCb inputCb, void* userData)
    : _requestId(requestId), _outputCb(outputCb), _progressCb(progressCb), _inputCb(inputCb), _userData(userData)
{
    native_logging::Logf(
        native_logging::Level::Debug,
        "CallbackSink",
        _requestId,
        "created hasOutput=%d hasProgress=%d hasInput=%d",
        _outputCb != nullptr ? 1 : 0,
        _progressCb != nullptr ? 1 : 0,
        _inputCb != nullptr ? 1 : 0);
}

bool CallbackSink::BeginInvoke()
{
    std::lock_guard<std::mutex> lock(_mutex);
    if (!_accepting)
    {
        native_logging::Log(native_logging::Level::Warning, "CallbackSink", _requestId, "callback rejected because sink is stopping");
        return false;
    }

    ++_inFlight;
    return true;
}

void CallbackSink::EndInvoke()
{
    std::lock_guard<std::mutex> lock(_mutex);
    if (_inFlight > 0)
    {
        --_inFlight;
    }

    if (_inFlight == 0)
    {
        _cv.notify_all();
    }
}

bool CallbackSink::HasProgress() const
{
    return _progressCb != nullptr;
}

bool CallbackSink::HasInput() const
{
    return _inputCb != nullptr;
}

uint64_t CallbackSink::RequestId() const
{
    return _requestId;
}

void CallbackSink::InvokeOutput(const char* utf8Json)
{
    if (!_outputCb || !BeginInvoke())
    {
        return;
    }

    ++_outputInvokeCount;
    native_logging::Logf(native_logging::Level::Debug, "CallbackSink", _requestId, "InvokeOutput count=%llu", static_cast<unsigned long long>(_outputInvokeCount));
    native_logging::LogPayload(native_logging::Level::Debug, "CallbackSink", _requestId, "output", utf8Json);
    _outputCb(utf8Json, _userData);
    EndInvoke();
}

void CallbackSink::InvokeProgress(const char* utf8Json)
{
    if (!_progressCb || !BeginInvoke())
    {
        return;
    }

    ++_progressInvokeCount;
    native_logging::Logf(native_logging::Level::Debug, "CallbackSink", _requestId, "InvokeProgress count=%llu", static_cast<unsigned long long>(_progressInvokeCount));
    native_logging::LogPayload(native_logging::Level::Debug, "CallbackSink", _requestId, "progress", utf8Json);
    _progressCb(utf8Json, _userData);
    EndInvoke();
}

void CallbackSink::InvokeInput(char* buffer, int maxLen)
{
    if (!_inputCb || !BeginInvoke())
    {
        if (buffer && maxLen > 0)
        {
            buffer[0] = '\0';
        }

        return;
    }

    ++_inputInvokeCount;
    native_logging::Logf(native_logging::Level::Info, "CallbackSink", _requestId, "input callback requested maxLen=%d", maxLen);
    _inputCb(buffer, maxLen, _userData);
    EndInvoke();
}

void CallbackSink::StopAndWait()
{
    std::unique_lock<std::mutex> lock(_mutex);
    native_logging::Logf(native_logging::Level::Info, "CallbackSink", _requestId, "StopAndWait begin inFlight=%d", _inFlight);
    _accepting = false;
    _cv.wait(lock, [this] { return _inFlight == 0; });
    native_logging::Logf(
        native_logging::Level::Info,
        "CallbackSink",
        _requestId,
        "StopAndWait complete output=%llu progress=%llu input=%llu",
        static_cast<unsigned long long>(_outputInvokeCount),
        static_cast<unsigned long long>(_progressInvokeCount),
        static_cast<unsigned long long>(_inputInvokeCount));
}

JsonUser::JsonUser(uint64_t requestId, P4OutputCb cb, void* ud, P4ProgressCb progressCb, P4InputCb inputCb)
    : _sink(std::make_shared<CallbackSink>(requestId, cb, progressCb, inputCb, ud))
{
    _buf.reserve(256);
    SetQuiet();
    native_logging::Log(native_logging::Level::Debug, "JsonUser", requestId, "constructed");
}

JsonUser::~JsonUser()
{
    if (_sink)
    {
        _sink->StopAndWait();
    }
}

int JsonUser::CanParallelProgress()
{
    return _sink->HasProgress() ? 1 : 0;
}

int JsonUser::ProgressIndicator()
{
    return _sink->HasProgress() ? 1 : 0;
}

ClientProgress* JsonUser::CreateProgress(int progressType, P4INT64 fileSize)
{
    if (!_sink->HasProgress())
    {
        return nullptr;
    }

    return new JsonProgress(_sink->RequestId(), progressType, _sink, static_cast<long long>(fileSize));
}

ClientProgress* JsonUser::CreateProgress(int progressType)
{
    if (!_sink->HasProgress())
    {
        return nullptr;
    }

    return new JsonProgress(_sink->RequestId(), progressType, _sink);
}

void JsonUser::OutputInfo(char level, const char* data)
{
    _buf = '{';
    AddEsc("code", "info");
    AddEsc("level", level);
    AddEsc("data", data);
    _buf.back() = '}';
    Send();
}

void JsonUser::OutputText(const char* data, int length)
{
    _buf = '{';
    AddEsc("code", "text");
    _buf += "\"data\":\"";
    json_escape_len(data, length, _buf);
    _buf += "\"}";
    Send();
}

void JsonUser::OutputStat(StrDict* list)
{
    _buf = R"({"code":"stat","data":{)";
    StrRef var;
    StrRef val;
    int i = 0;
    while (list->GetVar(i++, var, val))
    {
        _buf += '"';
        json_escape(var.Text(), _buf);
        _buf += "\":\"";
        json_escape(val.Text(), _buf);
        _buf += "\",";
    }

    if (_buf.back() == ',')
    {
        _buf.back() = '}';
    }

    _buf += "}";
    Send();
}

void JsonUser::Diff(FileSys* f1, FileSys* f2, int /*doPage*/, char* diffFlags, Error* e)
{
    if (!f1 || !f2)
    {
        _buf = "{\"code\":\"text\",\"data\":\"(diff skipped: null FileSys)\"}";
        Send();
        return;
    }

    if (!f1->IsTextual() || !f2->IsTextual())
    {
        _buf = "{\"code\":\"text\",\"data\":\"(... files differ ...)\"}";
        Send();
        return;
    }

    ::Diff d;
    DiffFlags flags(diffFlags ? diffFlags : "");
    d.SetInput(f1, f2, flags, e);
    if (e->Test())
    {
        HandleError(e);
        return;
    }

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
    if (!e->Test())
    {
        d.DiffWithFlags(flags);
    }

    d.CloseOutput(e);

    if (!e->Test())
    {
        std::fflush(tmpFile);
        std::rewind(tmpFile);
        char buf[4096];
        while (std::fgets(buf, sizeof(buf), tmpFile))
        {
            _buf.clear();
            _buf += "{\"code\":\"text\",\"data\":\"";
            json_escape_len(buf, static_cast<int>(std::strlen(buf)), _buf);
            _buf += "\"}";
            Send();
        }
    }

    if (tmpFile)
    {
        std::fclose(tmpFile);
    }

    if (e->Test())
    {
        HandleError(e);
    }
}

void JsonUser::Diff(FileSys* f1, FileSys* f2, FileSys* /*fout*/, int /*doPage*/, char* diffFlags, Error* e)
{
    if (!f1 || !f2)
    {
        _buf = "{\"code\":\"text\",\"data\":\"(diff skipped: null FileSys)\"}";
        Send();
        return;
    }

    if (!f1->IsTextual() || !f2->IsTextual())
    {
        _buf = "{\"code\":\"text\",\"data\":\"(... files differ ...)\"}";
        Send();
        return;
    }

    ::Diff d;
    DiffFlags flags(diffFlags ? diffFlags : "");
    if (!f1 || !f2)
    {
        e->Set(MsgClient::Fatal) << "Invalid FileSys pointers in Diff";
        HandleError(e);
        return;
    }

    d.SetInput(f1, f2, flags, e);
    if (e->Test())
    {
        HandleError(e);
        return;
    }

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
    if (!e->Test())
    {
        d.DiffWithFlags(flags);
    }

    d.CloseOutput(e);

    if (!e->Test())
    {
        std::fflush(tmpFile);
        std::rewind(tmpFile);
        char buf[4096];
        while (std::fgets(buf, sizeof(buf), tmpFile))
        {
            _buf.clear();
            _buf += "{\"code\":\"text\",\"data\":\"";
            json_escape_len(buf, static_cast<int>(std::strlen(buf)), _buf);
            _buf += "\"}";
            Send();
        }
    }

    if (tmpFile)
    {
        std::fclose(tmpFile);
    }

    if (e->Test())
    {
        HandleError(e);
    }
}

void JsonUser::HandleError(Error* e)
{
    StrBuf msg;
    e->Fmt(&msg, EF_PLAIN);
    _lastErrorMessage = msg.Text() ? msg.Text() : "";
    _sawRecoverableConnectionFailure = _sawRecoverableConnectionFailure
        || IsRecoverableConnectionFailure(_lastErrorMessage);

    _buf = '{';
    AddEsc("code", "error");
    AddEsc("severity", std::to_string(e->GetSeverity()).c_str());
    AddEsc("generic", std::to_string(e->GetGeneric()).c_str());
    AddEsc("data", msg.Text());
    _buf.back() = '}';
    Send();
}

void JsonUser::Prompt(const StrPtr& msg, StrBuf& response, int noEcho, Error* e)
{
    if (_sink->HasInput())
    {
        const int maxInputLen = 4096;
        char inputBuffer[maxInputLen];
        std::memset(inputBuffer, 0, maxInputLen);

        _sink->InvokeInput(inputBuffer, maxInputLen);
        response.Set(inputBuffer);
        return;
    }

    _buf = '{';
    AddEsc("code", "prompt");
    AddEsc("message", msg.Text());
    AddEsc("noEcho", noEcho ? "true" : "false");
    _buf.back() = '}';
    Send();

    e->Set(MsgClient::Fatal) << "Authentication required";
}

void JsonUser::InputData(StrBuf* response, Error* e)
{
    if (_sink->HasInput() && response)
    {
        const int maxInputLen = 4096;
        char inputBuffer[maxInputLen];
        std::memset(inputBuffer, 0, maxInputLen);

        _sink->InvokeInput(inputBuffer, maxInputLen);
        response->Set(inputBuffer);
    }
    else
    {
        _buf = '{';
        AddEsc("code", "input");
        AddEsc("data", "Input data requested but no callback available");
        _buf.back() = '}';
        Send();

        e->Set(MsgClient::Fatal) << "Interactive input not supported";
    }
}

bool JsonUser::SawRecoverableConnectionFailure() const
{
    return _sawRecoverableConnectionFailure;
}

const std::string& JsonUser::LastErrorMessage() const
{
    return _lastErrorMessage;
}
