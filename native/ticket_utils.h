#pragma once

#include "perforce_native_shared.h"

int p4_get_ticket_impl(
    const char* port,
    const char* user,
    const char* ticketFilePath,
    char** ticketOut,
    char** errOut);
