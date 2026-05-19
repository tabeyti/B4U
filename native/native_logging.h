#pragma once

#include <cstdint>
#include <string>

namespace native_logging
{
enum class Level
{
    Debug,
    Info,
    Warning,
    Error
};

bool IsEnabled();
bool IncludePayloads();
void Configure(bool enabled, bool includePayloads, const char* logFilePath);
void Log(Level level, const char* component, uint64_t requestId, const std::string& message);
void LogPayload(Level level, const char* component, uint64_t requestId, const char* label, const char* payload);
void Logf(Level level, const char* component, uint64_t requestId, const char* format, ...);
}
