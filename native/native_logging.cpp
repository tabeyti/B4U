#include "native_logging.h"

#include <array>
#include <cctype>
#include <chrono>
#include <cstdarg>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <ctime>
#include <mutex>
#include <sstream>
#include <thread>

#ifdef _WIN32
#include <direct.h>
#include <process.h>
#include <windows.h>
#else
#include <sys/stat.h>
#include <sys/types.h>
#include <unistd.h>
#endif

namespace
{
constexpr const char* EnabledEnvVar = "B4U_NATIVE_LOG_ENABLED";
constexpr const char* IncludePayloadsEnvVar = "B4U_NATIVE_LOG_INCLUDE_PAYLOADS";
constexpr const char* LogDirEnvVar = "B4U_NATIVE_LOG_DIR";
constexpr const char* LogFileEnvVar = "B4U_NATIVE_LOG_FILE";
constexpr size_t MaxPayloadLength = 4096;

std::mutex g_logMutex;
bool g_enabledConfigured = false;
bool g_includePayloadsConfigured = false;
bool g_enabled = false;
bool g_includePayloads = false;
std::string g_logFilePath;

bool EnvVarIsTrue(const char* name)
{
    const char* value = std::getenv(name);
    if (!value)
    {
        return false;
    }

    auto equalsIgnoreCase = [](const char* left, const char* right)
    {
        while (*left != '\0' && *right != '\0')
        {
            const unsigned char leftChar = static_cast<unsigned char>(*left);
            const unsigned char rightChar = static_cast<unsigned char>(*right);
            if (std::tolower(leftChar) != std::tolower(rightChar))
            {
                return false;
            }

            ++left;
            ++right;
        }

        return *left == '\0' && *right == '\0';
    };

    return std::strcmp(value, "1") == 0
        || equalsIgnoreCase(value, "true")
        || equalsIgnoreCase(value, "yes")
        || equalsIgnoreCase(value, "on");
}

std::string GetLogFilePath()
{
    if (!g_logFilePath.empty())
    {
        return g_logFilePath;
    }

    if (const char* explicitFile = std::getenv(LogFileEnvVar))
    {
        if (explicitFile[0] != '\0')
        {
            return explicitFile;
        }
    }

    std::string directory;
    if (const char* logDir = std::getenv(LogDirEnvVar))
    {
        if (logDir[0] != '\0')
        {
            directory = logDir;
        }
    }

    if (directory.empty())
    {
        directory = ".";
    }

#ifdef _WIN32
    _mkdir(directory.c_str());
    constexpr char separator = '\\';
#else
    mkdir(directory.c_str(), 0755);
    constexpr char separator = '/';
#endif

    if (!directory.empty() && directory.back() != '\\' && directory.back() != '/')
    {
        directory.push_back(separator);
    }

    directory += "native-perforce.log";
    return directory;
}

const char* ToLevelText(native_logging::Level level)
{
    switch (level)
    {
        case native_logging::Level::Debug: return "DBG";
        case native_logging::Level::Info: return "INF";
        case native_logging::Level::Warning: return "WRN";
        case native_logging::Level::Error: return "ERR";
        default: return "UNK";
    }
}

unsigned long GetProcessIdValue()
{
#ifdef _WIN32
    return static_cast<unsigned long>(GetCurrentProcessId());
#else
    return static_cast<unsigned long>(getpid());
#endif
}

unsigned long long GetThreadIdValue()
{
    return static_cast<unsigned long long>(std::hash<std::thread::id>{}(std::this_thread::get_id()));
}

std::string BuildTimestamp()
{
    using clock = std::chrono::system_clock;
    const auto now = clock::now();
    const auto millis = std::chrono::duration_cast<std::chrono::milliseconds>(now.time_since_epoch()) % 1000;
    const std::time_t nowTime = clock::to_time_t(now);

    std::tm timeParts{};
#ifdef _WIN32
    localtime_s(&timeParts, &nowTime);
#else
    localtime_r(&nowTime, &timeParts);
#endif

    char buffer[64];
    std::snprintf(
        buffer,
        sizeof(buffer),
        "%04d-%02d-%02d %02d:%02d:%02d.%03d",
        timeParts.tm_year + 1900,
        timeParts.tm_mon + 1,
        timeParts.tm_mday,
        timeParts.tm_hour,
        timeParts.tm_min,
        timeParts.tm_sec,
        static_cast<int>(millis.count()));
    return buffer;
}

std::string TruncatePayload(const char* payload)
{
    if (!payload)
    {
        return "<null>";
    }

    std::string text(payload);
    if (text.size() <= MaxPayloadLength)
    {
        return text;
    }

    text.resize(MaxPayloadLength);
    text += "...";
    return text;
}

void WriteLine(native_logging::Level level, const char* component, uint64_t requestId, const std::string& message)
{
    std::lock_guard<std::mutex> lock(g_logMutex);
    const std::string path = GetLogFilePath();
    FILE* file = std::fopen(path.c_str(), "a");
    if (!file)
    {
        return;
    }

    std::fprintf(
        file,
        "%s [%s] pid=%lu tid=%llu req=%llu %s - %s\n",
        BuildTimestamp().c_str(),
        ToLevelText(level),
        GetProcessIdValue(),
        GetThreadIdValue(),
        static_cast<unsigned long long>(requestId),
        component ? component : "native",
        message.c_str());
    std::fflush(file);
    std::fclose(file);
}
}

namespace native_logging
{
bool IsEnabled()
{
    if (g_enabledConfigured)
    {
        return g_enabled;
    }

    return EnvVarIsTrue(EnabledEnvVar);
}

bool IncludePayloads()
{
    if (g_includePayloadsConfigured)
    {
        return IsEnabled() && g_includePayloads;
    }

    return EnvVarIsTrue(EnabledEnvVar) && EnvVarIsTrue(IncludePayloadsEnvVar);
}

void Configure(bool enabled, bool includePayloads, const char* logFilePath)
{
    {
        std::lock_guard<std::mutex> lock(g_logMutex);
        g_enabledConfigured = true;
        g_includePayloadsConfigured = true;
        g_enabled = enabled;
        g_includePayloads = includePayloads;
        g_logFilePath = (logFilePath && logFilePath[0] != '\0') ? logFilePath : "";
    }

    if (enabled)
    {
        Logf(
            Level::Info,
            "NativeLogging",
            0,
            "configured enabled=%d includePayloads=%d path=%s",
            enabled ? 1 : 0,
            includePayloads ? 1 : 0,
            logFilePath ? logFilePath : "");
    }
}

void Log(Level level, const char* component, uint64_t requestId, const std::string& message)
{
    if (!IsEnabled())
    {
        return;
    }

    WriteLine(level, component, requestId, message);
}

void LogPayload(Level level, const char* component, uint64_t requestId, const char* label, const char* payload)
{
    if (!IncludePayloads())
    {
        return;
    }

    std::ostringstream stream;
    stream << (label ? label : "payload") << "=" << TruncatePayload(payload);
    WriteLine(level, component, requestId, stream.str());
}

void Logf(Level level, const char* component, uint64_t requestId, const char* format, ...)
{
    if (!IsEnabled())
    {
        return;
    }

    std::array<char, 4096> buffer{};
    va_list args;
    va_start(args, format);
#ifdef _WIN32
    vsnprintf_s(buffer.data(), buffer.size(), _TRUNCATE, format, args);
#else
    std::vsnprintf(buffer.data(), buffer.size(), format, args);
#endif
    va_end(args);

    WriteLine(level, component, requestId, buffer.data());
}
}
