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

    public async Task<PerforceCommandResult> ExecuteAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken = default)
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
