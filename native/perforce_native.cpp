#include "perforce_native_shared.h"
#include "pool.h"
#include "single_connection.h"
#include "ticket_utils.h"

extern "C" {

DLL_EXPORT void
p4_free_string(char* ptr)
{
    if (ptr)
    {
        std::free(ptr);
    }
}

DLL_EXPORT int
p4_get_ticket(const char* port, const char* user, const char* ticketFilePath,
              char** ticketOut, char** errOut)
{
    return p4_get_ticket_impl(port, user, ticketFilePath, ticketOut, errOut);
}

DLL_EXPORT P4Handle
p4_open(const char* port, const char* user,
        const char* client, const char* passwd, char** errOut)
{
    return p4_open_impl(port, user, client, passwd, errOut);
}

DLL_EXPORT int
p4_run(P4Handle h, const char* cmd, int argc,
       const char* const* argv, P4OutputCb cb, void* ud)
{
    return p4_run_impl(h, cmd, argc, argv, cb, ud);
}

DLL_EXPORT void
p4_close(P4Handle h)
{
    p4_close_impl(h);
}

DLL_EXPORT P4PoolHandle
p4_pool_create()
{
    return p4_pool_create_impl();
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
    return p4_pool_cancel_impl(poolHandle, requestId);
}

DLL_EXPORT void
p4_pool_destroy(P4PoolHandle poolHandle)
{
    p4_pool_destroy_impl(poolHandle);
}

} /* extern "C" */
