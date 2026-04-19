#pragma once

#include "perforce_native_shared.h"

class JsonProgress : public ClientProgress
{
    P4ProgressCb _cb;
    void* _ud;
    int _progressType;
    int _units = 0;
    long _total = 0;
    long _current = 0;
    long long _fileSize = 0;
    std::string _description;

    void Emit(bool done = false, int fail = 0);

public:
    JsonProgress(int progressType, P4ProgressCb cb, void* ud, long long fileSize = 0);

    void Description(const StrPtr* desc, int units) override;
    void Total(long total) override;
    int Update(long current) override;
    void Done(int fail) override;
};

class JsonUser : public ClientUser
{
    P4OutputCb _cb;
    P4ProgressCb _progressCb;
    P4InputCb _inputCb;
    void* _ud;
    std::string _buf;

    void Send();
    void AddEsc(const char* key, const char* val);
    void AddEsc(const char* key, char level);

public:
    JsonUser(P4OutputCb cb, void* ud, P4ProgressCb progressCb = nullptr, P4InputCb inputCb = nullptr);

    int CanParallelProgress() override;
    int ProgressIndicator() override;
    ClientProgress* CreateProgress(int progressType, P4INT64 fileSize) override;
    ClientProgress* CreateProgress(int progressType) override;
    void OutputInfo(char level, const char* data) override;
    void OutputText(const char* data, int length) override;
    void OutputStat(StrDict* list) override;
    void Diff(FileSys* f1, FileSys* f2, int doPage, char* diffFlags, Error* e) override;
    void Diff(FileSys* f1, FileSys* f2, FileSys* fout, int doPage, char* diffFlags, Error* e) override;
    void HandleError(Error* e) override;
    void Prompt(const StrPtr& msg, StrBuf& response, int noEcho, Error* e) override;
    void InputData(StrBuf* response, Error* e) override;
};
