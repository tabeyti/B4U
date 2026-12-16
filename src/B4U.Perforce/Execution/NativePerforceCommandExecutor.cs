using B4U.Perforce.Models;
using B4U.Perforce.Native;

namespace B4U.Perforce.Execution;

internal sealed class NativePerforceCommandExecutor : IPerforceCommandExecutor
{
    private readonly PerforceConnectionPool _connectionPool;

    public NativePerforceCommandExecutor(PerforceConnectionPool connectionPool)
    {
        _connectionPool = connectionPool;
    }

    public bool TryCancel(Guid commandId) => _connectionPool.CancelNativeCommand(commandId);

    public void ResetConnection(PerforceConnectionSettings connection)
    {
        _connectionPool.DropConnection(connection.Port, connection.User, connection.Client);
    }

    public async Task<PerforceCommandResult> ExecuteAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await ExecuteOnceAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (PerforceException ex) when (IsRecoverableConnectionFailure(ex.Message))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await ExecuteOnceAsync(request, cancellationToken).ConfigureAwait(false);
        }
    }

    internal static bool IsRecoverableConnectionFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        return message.Contains("TCP send failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("WSAECONNRESET", StringComparison.OrdinalIgnoreCase)
            || message.Contains("WASAECONNRESET", StringComparison.OrdinalIgnoreCase)
            || message.Contains("connection reset", StringComparison.OrdinalIgnoreCase)
            || message.Contains("forcibly closed by the remote host", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<PerforceCommandResult> ExecuteOnceAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PerforceCommandResult result;
        switch (request.Transport)
        {
            case PerforceCommandTransport.NativeWithInput:
                if (request.InputProvider is null)
                {
                    throw new InvalidOperationException("Input provider is required for NativeWithInput commands.");
                }

                result = await _connectionPool
                    .RunWithInputDetailedAsync(
                        request.Connection.Port,
                        request.Connection.User,
                        request.Connection.Client,
                        request.Connection.Password,
                        request.Command,
                        [.. request.Args],
                        request.InputProvider)
                    .ConfigureAwait(false);
                break;

            case PerforceCommandTransport.NativeRaw:
                result = await _connectionPool
                    .RunRawDetailedAsync(
                        request.Connection.Port,
                        request.Connection.User,
                        request.Connection.Client,
                        request.Connection.Password,
                        request.Command,
                        request.CommandId,
                        [.. request.Args])
                    .ConfigureAwait(false);
                break;

            case PerforceCommandTransport.NativeJson:
                if (request.ProgressMode is PerforceCommandProgressMode.Progress or PerforceCommandProgressMode.DirectCallback)
                {
                    Action<PerforceProgressUpdate>? progressHandler = request.ProgressMode switch
                    {
                        PerforceCommandProgressMode.Progress => update => request.Progress?.Report(update),
                        PerforceCommandProgressMode.DirectCallback => request.DirectProgressCallback,
                        _ => null
                    };

                    result = await _connectionPool
                        .RunWithProgressDetailedAsync(
                            request.Connection.Port,
                            request.Connection.User,
                            request.Connection.Client,
                            request.Connection.Password,
                            request.Command,
                            request.CommandId,
                            progressHandler,
                            request.DirectOutputCallback,
                            request.CollectOutput,
                            [.. request.Args])
                        .ConfigureAwait(false);
                }
                else
                {
                    result = await _connectionPool
                        .RunDetailedAsync(
                            request.Connection.Port,
                            request.Connection.User,
                            request.Connection.Client,
                            request.Connection.Password,
                            request.Command,
                            request.CommandId,
                            [.. request.Args])
                        .ConfigureAwait(false);
                }
                break;

            default:
                throw new InvalidOperationException($"Native executor cannot handle transport {request.Transport}.");
        }

        return result;
    }
}
