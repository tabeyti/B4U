using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Perforce.Models;

namespace B4U.Services.Base;

/// <summary>
/// Defines the adapter-facing operations used by <see cref="FileContextMenuService"/>.
/// </summary>
public interface IFileContextMenuCommandRelay
{
    Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);
    Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null);
    Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null);
    Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles);
    Task<CommandResult> RevertUnchangedFilesAsync(IReadOnlyList<string> depotFiles);
    Task<CommandResult> ReopenFilesToChangeAsync(IReadOnlyList<string> depotFiles, string targetChangeId);
    Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);
    Task ApplyRefreshPlanAsync(RefreshPlan? plan);
    string? GetSelectedPendingChangeId();
    Task<string?> PickPendingChangelistAsync(string title, string confirmText, string? preferredChangeId = null);
    ExternalToolDefinition? GetSubmitOverrideTool();
    Task<CommandResult> SubmitPendingChangeAsync(string changeId);
    Task<string?> TryGetSinglePendingNumberedChangelistForDepotPathsAsync(IReadOnlyList<string> depotPaths);
    Task OpenFileInEditorAsync(string depotFile, bool isLocal = false);
    Task OpenLocalPathInEditorAsync(string localPath);
    Task OpenFolderInExplorerAsync(string localPath);
    Task ShowDiffRequestAsync(DiffRequest request);
    Task ShowBlameAsync(BlameRequest request);
    Task OpenDiffRequestInNewTabAsync(DiffRequest request);
    Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false);
    Task DiffAgainstWorkspaceAsync(string depotRevisionSpec);
    Task ShowInNavigatorAsync(string depotFile);
    Task ShowInHistoryAsync(string depotFile);
    Task ShowInRevisionGraphAsync(string depotFile);
    Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = true);
    Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = true);
    Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = true);
    Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = true);
    Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);
    Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotFiles);
    Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths);
    Task AddFileBookmarkAsync(string depotPath);
    Task AddFolderBookmarkAsync(string depotPath);
    Task AddChangelistBookmarkAsync(string changeNumber);
    Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false);
    Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths);
    Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths);
    Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths);
    Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null);
    Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null);
    Task ShowInSwarmAsync(string depotPath);
    Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null);
    Task ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null);
    Task ShowTagWithLabelForDepotPathsAsync(IReadOnlyList<string> depotPaths, bool workspaceRevisions);
    Task ShowTagWithLabelForRevisionSpecsAsync(IReadOnlyList<string> revisionSpecs);
    Task ShowTagWithLabelForSubmittedChangeAsync(string changeId);
    Task ShowTagWithLabelForSubmittedFilesAsync(IReadOnlyList<DescribeFile> files);
}
