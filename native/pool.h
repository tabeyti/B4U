#pragma once

#include "perforce_native_shared.h"

P4PoolHandle p4_pool_create_impl();

int p4_pool_run_async_ex_impl(
    P4PoolHandle poolHandle,
    const char* port,
    const char* user,
    const char* client,
    const char* password,
    const char* cmd,
    int argc,
    const char* const* argv,
    P4OutputCb cb,
    void* userData,
    uint64_t requestId);

int p4_pool_run_async_with_progress_ex_impl(
    P4PoolHandle poolHandle,
    const char* port,
    const char* user,
    const char* client,
    const char* password,
    const char* cmd,
    int argc,
    const char* const* argv,
    P4OutputCb cb,
    P4ProgressCb progressCb,
    void* userData,
    uint64_t requestId);

int p4_pool_run_raw_async_ex_impl(
    P4PoolHandle poolHandle,
    const char* port,
    const char* user,
    const char* client,
    const char* password,
    const char* cmd,
    int argc,
    const char* const* argv,
    P4OutputCb cb,
    void* userData,
    uint64_t requestId);

int p4_pool_run_with_input_async_ex_impl(
    P4PoolHandle poolHandle,
    const char* port,
    const char* user,
    const char* client,
    const char* password,
    const char* cmd,
    int argc,
    const char* const* argv,
    P4OutputCb cb,
    P4InputCb inputCb,
    void* userData,
    uint64_t requestId);

int p4_pool_cancel_impl(P4PoolHandle poolHandle, uint64_t requestId);
int p4_pool_drop_connection_impl(P4PoolHandle poolHandle, const char* port, const char* user, const char* client);
void p4_pool_destroy_impl(P4PoolHandle poolHandle);
