using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Handles sync workflows.
/// </summary>
public interface ISyncWorkflowService
{
    /// <summary>
    /// Sync files to head revision with progress tracking.
    /// </summary>
    Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths);

    /// <summary>
    /// Syncs opened files to head revision without using a preview gate.
    /// </summary>
    Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths);

    /// <summary>
    /// Removes files from the local workspace by syncing to revision <c>#0</c>.
    /// </summary>
    Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths);

    /// <summary>
    /// Sync files to a specific revision with options.
    /// </summary>
    Task<CommandResult> SyncToRevisionAsync(
        IReadOnlyList<string> paths,
        string? revision = null,
        B4U.Perforce.Models.SyncOptions? options = null);

    /// <summary>
    /// Shows the get revision dialog for advanced sync options.
    /// </summary>
    Task ShowGetRevisionDialogAsync(
        IReadOnlyList<string> paths,
        bool isFromHistory = false,
        string? historyChangeId = null);
}
