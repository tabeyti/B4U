#include "json_user.h"

void
JsonProgress::Emit(bool done, int fail)
{
    if (!_cb)
    {
        return;
    }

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
    _cb(buf.c_str(), _ud);
}

JsonProgress::JsonProgress(int progressType, P4ProgressCb cb, void* ud, long long fileSize)
    : _cb(cb), _ud(ud), _progressType(progressType), _fileSize(fileSize)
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
    _cb(_buf.c_str(), _ud);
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

JsonUser::JsonUser(P4OutputCb cb, void* ud, P4ProgressCb progressCb, P4InputCb inputCb)
    : _cb(cb), _progressCb(progressCb), _inputCb(inputCb), _ud(ud)
{
    _buf.reserve(256);
    SetQuiet();
}

int JsonUser::CanParallelProgress()
{
    return _progressCb ? 1 : 0;
}

int JsonUser::ProgressIndicator()
{
    return _progressCb ? 1 : 0;
}

ClientProgress* JsonUser::CreateProgress(int progressType, P4INT64 fileSize)
{
    if (!_progressCb)
    {
        return nullptr;
    }

    return new JsonProgress(progressType, _progressCb, _ud, static_cast<long long>(fileSize));
}

ClientProgress* JsonUser::CreateProgress(int progressType)
{
    if (!_progressCb)
    {
        return nullptr;
    }

    return new JsonProgress(progressType, _progressCb, _ud);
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
            _buf += "{\\\"code\\\":\\\"text\\\",\\\"data\\\":\\\"";
            json_escape_len(buf, static_cast<int>(std::strlen(buf)), _buf);
            _buf += "\\\"}";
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
    if (_inputCb)
    {
        const int maxInputLen = 4096;
        char inputBuffer[maxInputLen];
        std::memset(inputBuffer, 0, maxInputLen);

        _inputCb(inputBuffer, maxInputLen, _ud);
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
    if (_inputCb && response)
    {
        const int maxInputLen = 4096;
        char inputBuffer[maxInputLen];
        std::memset(inputBuffer, 0, maxInputLen);

        _inputCb(inputBuffer, maxInputLen, _ud);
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
