#include "perforce_native_shared.h"
#include "native_logging.h"
#include "pool.h"
#include "single_connection.h"
#include "ticket_utils.h"

#ifdef _WIN32
#include <windows.h>
#include <dbghelp.h>
#include <atomic>
#include <cstdio>
#endif

#ifdef _WIN32
namespace
{
std::atomic<long> g_dumpWriteInProgress{0};
PVOID g_vectoredExceptionHandler = nullptr;

bool IsDumpWorthyException(DWORD code)
{
    return code == EXCEPTION_ACCESS_VIOLATION
        || code == EXCEPTION_ILLEGAL_INSTRUCTION
        || code == EXCEPTION_STACK_OVERFLOW
        || code == EXCEPTION_ARRAY_BOUNDS_EXCEEDED
        || code == EXCEPTION_DATATYPE_MISALIGNMENT
        || code == EXCEPTION_IN_PAGE_ERROR;
}

void ResolveDumpDirectory(char* buffer, DWORD bufferLength)
{
    DWORD length = GetEnvironmentVariableA("B4U_NATIVE_CRASH_DUMP_DIR", buffer, bufferLength);
    if (length > 0 && length < bufferLength)
    {
        CreateDirectoryA(buffer, nullptr);
        return;
    }

    length = GetTempPathA(bufferLength, buffer);
    if (length == 0 || length >= bufferLength)
    {
        std::snprintf(buffer, bufferLength, ".");
        return;
    }

    size_t offset = std::strlen(buffer);
    if (offset > 0 && buffer[offset - 1] != '\\' && buffer[offset - 1] != '/')
    {
        std::snprintf(buffer + offset, bufferLength - offset, "\\");
        offset = std::strlen(buffer);
    }

    std::snprintf(buffer + offset, bufferLength - offset, "B4U.NativeDumps");
    CreateDirectoryA(buffer, nullptr);
}

LONG CALLBACK B4UNativeVectoredExceptionHandler(PEXCEPTION_POINTERS exceptionPointers)
{
    if (!exceptionPointers || !exceptionPointers->ExceptionRecord)
    {
        return EXCEPTION_CONTINUE_SEARCH;
    }

    if (!IsDumpWorthyException(exceptionPointers->ExceptionRecord->ExceptionCode))
    {
        return EXCEPTION_CONTINUE_SEARCH;
    }

    if (g_dumpWriteInProgress.exchange(1) != 0)
    {
        return EXCEPTION_CONTINUE_SEARCH;
    }

    char dumpDirectory[MAX_PATH]{};
    ResolveDumpDirectory(dumpDirectory, static_cast<DWORD>(sizeof(dumpDirectory)));

    SYSTEMTIME now;
    GetSystemTime(&now);

    char dumpPath[MAX_PATH]{};
    std::snprintf(
        dumpPath,
        sizeof(dumpPath),
        "%s\\B4U-native-crash-%lu-%04u%02u%02u-%02u%02u%02u.dmp",
        dumpDirectory,
        GetCurrentProcessId(),
        now.wYear,
        now.wMonth,
        now.wDay,
        now.wHour,
        now.wMinute,
        now.wSecond);

    HANDLE file = CreateFileA(
        dumpPath,
        GENERIC_WRITE,
        0,
        nullptr,
        CREATE_ALWAYS,
        FILE_ATTRIBUTE_NORMAL,
        nullptr);

    if (file != INVALID_HANDLE_VALUE)
    {
        MINIDUMP_EXCEPTION_INFORMATION exceptionInfo;
        exceptionInfo.ThreadId = GetCurrentThreadId();
        exceptionInfo.ExceptionPointers = exceptionPointers;
        exceptionInfo.ClientPointers = FALSE;

        MiniDumpWriteDump(
            GetCurrentProcess(),
            GetCurrentProcessId(),
            file,
            MiniDumpWithFullMemory,
            &exceptionInfo,
            nullptr,
            nullptr);

        CloseHandle(file);
    }

    return EXCEPTION_CONTINUE_SEARCH;
}
}
#endif

extern "C" {

DLL_EXPORT void
p4_free_string(char* ptr)
{
    native_logging::Log(native_logging::Level::Debug, "Exports", 0, "p4_free_string");
    if (ptr)
    {
        std::free(ptr);
    }
}

DLL_EXPORT int
p4_get_ticket(const char* port, const char* user, const char* ticketFilePath,
              char** ticketOut, char** errOut)
{
    native_logging::Logf(
        native_logging::Level::Info,
        "Exports",
        0,
        "p4_get_ticket port=%s user=%s ticketFile=%s",
        port ? port : "",
        user ? user : "",
        ticketFilePath ? ticketFilePath : "");
    return p4_get_ticket_impl(port, user, ticketFilePath, ticketOut, errOut);
}

DLL_EXPORT P4Handle
p4_open(const char* port, const char* user,
        const char* client, const char* passwd, char** errOut)
{
    native_logging::Logf(
        native_logging::Level::Info,
        "Exports",
        0,
        "p4_open port=%s user=%s client=%s hasPassword=%d",
        port ? port : "",
        user ? user : "",
        client ? client : "",
        (passwd && passwd[0] != '\0') ? 1 : 0);
    return p4_open_impl(port, user, client, passwd, errOut);
}

DLL_EXPORT int
p4_run(P4Handle h, const char* cmd, int argc,
       const char* const* argv, P4OutputCb cb, void* ud)
{
    native_logging::Logf(native_logging::Level::Info, "Exports", 0, "p4_run cmd=%s argc=%d", cmd ? cmd : "", argc);
    return p4_run_impl(h, cmd, argc, argv, cb, ud);
}

DLL_EXPORT void
p4_close(P4Handle h)
{
    native_logging::Log(native_logging::Level::Info, "Exports", 0, "p4_close");
    p4_close_impl(h);
}

DLL_EXPORT P4PoolHandle
p4_pool_create()
{
    native_logging::Log(native_logging::Level::Info, "Exports", 0, "p4_pool_create");
    return p4_pool_create_impl();
}

DLL_EXPORT void
p4_configure_logging(int enabled, int includePayloads, const char* logFilePath)
{
    native_logging::Configure(enabled != 0, includePayloads != 0, logFilePath);
}

DLL_EXPORT int
p4_pool_run_async(P4PoolHandle poolHandle,
                  const char* port, const char* user, const char* client, const char* password,
                  const char* cmd, int argc, const char* const* argv,
                  P4OutputCb cb, void* userData)
{
    return p4_pool_run_async_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, userData, 0);
}

DLL_EXPORT int
p4_pool_run_async_with_progress(P4PoolHandle poolHandle,
                                const char* port, const char* user, const char* client, const char* password,
                                const char* cmd, int argc, const char* const* argv,
                                P4OutputCb cb, P4ProgressCb progressCb, void* userData)
{
    return p4_pool_run_async_with_progress_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, progressCb, userData, 0);
}

DLL_EXPORT int
p4_pool_run_async_ex(P4PoolHandle poolHandle,
                     const char* port, const char* user, const char* client, const char* password,
                     const char* cmd, int argc, const char* const* argv,
                     P4OutputCb cb, void* userData, uint64_t requestId)
{
    return p4_pool_run_async_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, userData, requestId);
}

DLL_EXPORT int
p4_pool_run_async_with_progress_ex(P4PoolHandle poolHandle,
                                   const char* port, const char* user, const char* client, const char* password,
                                   const char* cmd, int argc, const char* const* argv,
                                   P4OutputCb cb, P4ProgressCb progressCb, void* userData, uint64_t requestId)
{
    return p4_pool_run_async_with_progress_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, progressCb, userData, requestId);
}

DLL_EXPORT int
p4_pool_run_raw_async(P4PoolHandle poolHandle,
                      const char* port, const char* user, const char* client, const char* password,
                      const char* cmd, int argc, const char* const* argv,
                      P4OutputCb cb, void* userData)
{
    return p4_pool_run_raw_async_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, userData, 0);
}

DLL_EXPORT int
p4_pool_run_raw_async_ex(P4PoolHandle poolHandle,
                         const char* port, const char* user, const char* client, const char* password,
                         const char* cmd, int argc, const char* const* argv,
                         P4OutputCb cb, void* userData, uint64_t requestId)
{
    return p4_pool_run_raw_async_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, userData, requestId);
}

DLL_EXPORT int
p4_pool_run_with_input_async(P4PoolHandle poolHandle,
                             const char* port, const char* user, const char* client, const char* password,
                             const char* cmd, int argc, const char* const* argv,
                             P4OutputCb cb, P4InputCb inputCb, void* userData)
{
    return p4_pool_run_with_input_async_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, inputCb, userData, 0);
}

DLL_EXPORT int
p4_pool_run_with_input_async_ex(P4PoolHandle poolHandle,
                                const char* port, const char* user, const char* client, const char* password,
                                const char* cmd, int argc, const char* const* argv,
                                P4OutputCb cb, P4InputCb inputCb, void* userData, uint64_t requestId)
{
    return p4_pool_run_with_input_async_ex_impl(
        poolHandle, port, user, client, password, cmd, argc, argv, cb, inputCb, userData, requestId);
}

DLL_EXPORT int
p4_pool_cancel(P4PoolHandle poolHandle, uint64_t requestId)
{
    native_logging::Logf(native_logging::Level::Warning, "Exports", requestId, "p4_pool_cancel");
    return p4_pool_cancel_impl(poolHandle, requestId);
}

DLL_EXPORT int
p4_pool_drop_connection(P4PoolHandle poolHandle, const char* port, const char* user, const char* client)
{
    native_logging::Logf(
        native_logging::Level::Warning,
        "Exports",
        0,
        "p4_pool_drop_connection port=%s user=%s client=%s",
        port ? port : "",
        user ? user : "",
        client ? client : "");
    return p4_pool_drop_connection_impl(poolHandle, port, user, client);
}

DLL_EXPORT void
p4_pool_destroy(P4PoolHandle poolHandle)
{
    native_logging::Log(native_logging::Level::Info, "Exports", 0, "p4_pool_destroy");
    p4_pool_destroy_impl(poolHandle);
}

} /* extern "C" */

#ifdef _WIN32
BOOL APIENTRY DllMain(HMODULE, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        native_logging::Log(native_logging::Level::Info, "DllMain", 0, "DLL_PROCESS_ATTACH");
        if (!g_vectoredExceptionHandler)
        {
            g_vectoredExceptionHandler = AddVectoredExceptionHandler(1, B4UNativeVectoredExceptionHandler);
        }
    }
    else if (reason == DLL_PROCESS_DETACH)
    {
        native_logging::Log(native_logging::Level::Info, "DllMain", 0, "DLL_PROCESS_DETACH");
        if (g_vectoredExceptionHandler)
        {
            RemoveVectoredExceptionHandler(g_vectoredExceptionHandler);
            g_vectoredExceptionHandler = nullptr;
        }
    }

    return TRUE;
}
#endif
