#pragma once

#ifdef _WIN32
    #define DLL_EXPORT __declspec(dllexport)
#else
    #define DLL_EXPORT __attribute__((visibility("default")))
#endif

#include "p4/clientapi.h"
#include "p4/clientprog.h"
#include "p4/diff.h"
#include "p4/error.h"
#include "p4/hostenv.h"
#include "p4/i18napi.h"
#include "p4/msgclient.h"
#include "p4/p4libs.h"
#include "p4/strtable.h"
#include "p4/ticket.h"

#include <atomic>
#include <condition_variable>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <future>
#include <memory>
#include <mutex>
#include <queue>
#include <string>
#include <thread>
#include <unordered_map>
#include <utility>
#include <vector>

typedef void (*P4OutputCb)(const char* utf8Json, void* userData);
typedef void (*P4InputCb)(char* buffer, int maxLen, void* userData);
typedef void (*P4ProgressCb)(const char* utf8Json, void* userData);

typedef void* P4Handle;
typedef void* P4PoolHandle;

char* alloc_copied_cstr(const std::string& message);
void set_err(char** errOut, const std::string& message);
void json_escape(const char* src, std::string& out);
void json_escape_len(const char* src, int len, std::string& out);
