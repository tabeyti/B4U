#pragma once

#include "perforce_native_shared.h"

P4Handle p4_open_impl(
    const char* port,
    const char* user,
    const char* client,
    const char* passwd,
    char** errOut);

int p4_run_impl(
    P4Handle h,
    const char* cmd,
    int argc,
    const char* const* argv,
    P4OutputCb cb,
    void* ud);

void p4_close_impl(P4Handle h);
