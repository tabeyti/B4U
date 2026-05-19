#include "single_connection.h"

#include "json_user.h"

namespace
{
struct P4ClientCtx
{
    ClientApi api;
    Error initErr;
    std::mutex runMtx;
};
}

P4Handle
p4_open_impl(const char* port, const char* user,
             const char* client, const char* passwd, char** errOut)
{
    auto ctx = std::make_unique<P4ClientCtx>();

    P4Libraries::Initialize(P4LIBRARIES_INIT_ALL, &ctx->initErr);
    if (ctx->initErr.Test())
    {
        StrBuf buf;
        ctx->initErr.Fmt(&buf, EF_PLAIN);
        if (errOut)
        {
            *errOut = alloc_copied_cstr(buf.Text() ? buf.Text() : "");
        }

        return nullptr;
    }

    if (port) { ctx->api.SetPort(port); }
    if (user) { ctx->api.SetUser(user); }
    if (client) { ctx->api.SetClient(client); }
    if (passwd) { ctx->api.SetPassword(passwd); }

    ctx->api.SetProtocol("tag");
    ctx->api.Init(&ctx->initErr);

    if (ctx->initErr.Test())
    {
        StrBuf buf;
        ctx->initErr.Fmt(&buf, EF_PLAIN);
        if (errOut)
        {
            *errOut = alloc_copied_cstr(buf.Text() ? buf.Text() : "");
        }

        return nullptr;
    }

    return ctx.release();
}

int
p4_run_impl(P4Handle h, const char* cmd, int argc,
            const char* const* argv, P4OutputCb cb, void* ud)
{
    if (!h || !cmd || !cb)
    {
        return -1;
    }

    auto* ctx = static_cast<P4ClientCtx*>(h);
    std::lock_guard<std::mutex> lock(ctx->runMtx);

    JsonUser ju(0, cb, ud);
    ctx->api.SetArgv(argc, const_cast<char* const*>(argv));
    ctx->api.Run(cmd, &ju);
    return 0;
}

void
p4_close_impl(P4Handle h)
{
    if (!h)
    {
        return;
    }

    auto* ctx = static_cast<P4ClientCtx*>(h);
    Error e;
    ctx->api.Final(&e);
    P4Libraries::Shutdown(P4LIBRARIES_INIT_ALL, &e);
    delete ctx;
}
