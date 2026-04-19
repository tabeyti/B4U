#include "perforce_native_shared.h"

char*
alloc_copied_cstr(const std::string& message)
{
    char* output = static_cast<char*>(std::malloc(message.size() + 1));
    if (output)
    {
        std::memcpy(output, message.c_str(), message.size() + 1);
    }

    return output;
}

void
set_err(char** errOut, const std::string& message)
{
    if (!errOut)
    {
        return;
    }

    *errOut = alloc_copied_cstr(message);
}

void
json_escape(const char* src, std::string& out)
{
    for (const unsigned char* p = reinterpret_cast<const unsigned char*>(src); *p; ++p)
    {
        switch (*p)
        {
        case '\"': out += "\\\""; break;
        case '\\': out += "\\\\"; break;
        case '\b': out += "\\b";  break;
        case '\f': out += "\\f";  break;
        case '\n': out += "\\n";  break;
        case '\r': out += "\\r";  break;
        case '\t': out += "\\t";  break;
        default:
            if (*p < 0x20)
            {
                char buf[7];
                std::snprintf(buf, sizeof(buf), "\\u%04x", *p);
                out += buf;
            }
            else
            {
                out += static_cast<char>(*p);
            }
        }
    }
}

void
json_escape_len(const char* src, int len, std::string& out)
{
    for (int i = 0; i < len; ++i)
    {
        const unsigned char c = static_cast<unsigned char>(src[i]);
        switch (c)
        {
        case '\"': out += "\\\""; break;
        case '\\': out += "\\\\"; break;
        case '\b': out += "\\b";  break;
        case '\f': out += "\\f";  break;
        case '\n': out += "\\n";  break;
        case '\r': out += "\\r";  break;
        case '\t': out += "\\t";  break;
        default:
            if (c < 0x20)
            {
                char buf[7];
                std::snprintf(buf, sizeof(buf), "\\u%04x", c);
                out += buf;
            }
            else
            {
                out += static_cast<char>(c);
            }
        }
    }
}
