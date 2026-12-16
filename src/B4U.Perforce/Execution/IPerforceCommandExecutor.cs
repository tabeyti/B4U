using B4U.Perforce.Models;

namespace B4U.Perforce.Execution;

internal interface IPerforceCommandExecutor
{
    Task<PerforceCommandResult> ExecuteAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken = default);

    bool TryCancel(Guid commandId);

    void ResetConnection(PerforceConnectionSettings connection)
    {
    }
}
