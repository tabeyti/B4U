using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;

namespace B4U.Services.Workflows;

/// <summary>
/// Adapts file context menu requests to their owning workflow services.
/// </summary>
public sealed class FileContextMenuCommandRelay : IFileContextMenuCommandRelay
{
    private readonly IPendingFileWorkflowService _pendingFileWorkflowService;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IFileOpenService _fileOpenService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IResolveWorkflowService _resolveWorkflowService;
    private readonly IPathResolutionService _pathResolutionService;
    private readonly IBookmarkWorkflowService _bookmarkWorkflowService;
    private readonly ISyncWorkflowService _syncWorkflowService;
    private readonly IReconcileWorkflowService _reconcileWorkflowService;
    private readonly IFileOperationService _fileOperationService;
    private readonly IPendingChangelistPicker _pendingChangelistPicker;
    private readonly ISubmitWorkflowService _submitWorkflowService;
    private readonly IExternalToolService _externalToolService;
    private readonly ILabelWorkflowService _labelWorkflowService;
    private readonly B4U.Perforce.PerforceService _perforceService;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileContextMenuCommandRelay"/> class.
    /// </summary>
    public FileContextMenuCommandRelay(
        IPendingFileWorkflowService pendingFileWorkflowService,
        IRefreshCoordinator refreshCoordinator,
        IFileOpenService fileOpenService,
        IDiffCoordinatorService diffCoordinatorService,
        IToolNavigationService toolNavigationService,
        IResolveWorkflowService resolveWorkflowService,
        IPathResolutionService pathResolutionService,
        IBookmarkWorkflowService bookmarkWorkflowService,
        ISyncWorkflowService syncWorkflowService,
        IReconcileWorkflowService reconcileWorkflowService,
        IFileOperationService fileOperationService,
        IPendingChangelistPicker pendingChangelistPicker,
        ISubmitWorkflowService submitWorkflowService,
        IExternalToolService externalToolService,
        ILabelWorkflowService labelWorkflowService,
        B4U.Perforce.PerforceService perforceService)
    {
        _pendingFileWorkflowService = pendingFileWorkflowService;
        _refreshCoordinator = refreshCoordinator;
        _fileOpenService = fileOpenService;
        _diffCoordinatorService = diffCoordinatorService;
        _toolNavigationService = toolNavigationService;
        _resolveWorkflowService = resolveWorkflowService;
        _pathResolutionService = pathResolutionService;
        _bookmarkWorkflowService = bookmarkWorkflowService;
        _syncWorkflowService = syncWorkflowService;
        _reconcileWorkflowService = reconcileWorkflowService;
        _fileOperationService = fileOperationService;
        _pendingChangelistPicker = pendingChangelistPicker;
        _submitWorkflowService = submitWorkflowService;
        _externalToolService = externalToolService;
        _labelWorkflowService = labelWorkflowService;
        _perforceService = perforceService;
    }

    /// <inheritdoc />
    public Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
        _pendingFileWorkflowService.ShelveFilesAsync(depotFiles, changeId);

    /// <inheritdoc />
    public Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null) =>
        _pendingFileWorkflowService.UnshelveFilesAsync(depotFiles, sourceChangeId, targetChangeId);

    /// <inheritdoc />
    public Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null) =>
        _pendingFileWorkflowService.CheckoutFilesAsync(depotPaths, changeId);

    /// <inheritdoc />
    public Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles) =>
        _pendingFileWorkflowService.RevertFilesAsync(depotFiles);

    /// <inheritdoc />
    public Task<CommandResult> RevertUnchangedFilesAsync(IReadOnlyList<string> depotFiles) =>
        _fileOperationService.RevertUnchangedFilesAsync(depotFiles);

    /// <inheritdoc />
    public Task<CommandResult> ReopenFilesToChangeAsync(IReadOnlyList<string> depotFiles, string targetChangeId) =>
        _fileOperationService.ReopenFilesToChangeAsync(depotFiles, targetChangeId);

    /// <inheritdoc />
    public Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
        _pendingFileWorkflowService.DeleteShelvedFilesAsync(depotFiles, changeId);

    /// <inheritdoc />
    public Task ApplyRefreshPlanAsync(RefreshPlan? plan) =>
        _refreshCoordinator.ApplyRefreshPlanAsync(plan);

    /// <inheritdoc />
    public string? GetSelectedPendingChangeId() =>
        _pendingFileWorkflowService.GetSelectedPendingChangeId();

    /// <inheritdoc />
    public Task<string?> PickPendingChangelistAsync(string title, string confirmText, string? preferredChangeId = null) =>
        _pendingChangelistPicker.PickAsync(title, confirmText, preferredChangeId);

    /// <inheritdoc />
    public ExternalToolDefinition? GetSubmitOverrideTool() =>
        _externalToolService.GetSubmitOverrideTool();

    /// <inheritdoc />
    public Task<CommandResult> SubmitPendingChangeAsync(string changeId) =>
        _submitWorkflowService.SubmitPendingChangeAsync(changeId);

    /// <inheritdoc />
    public Task<string?> TryGetSinglePendingNumberedChangelistForDepotPathsAsync(IReadOnlyList<string> depotPaths) =>
        _fileOperationService.TryGetSinglePendingNumberedChangelistForDepotPathsAsync(depotPaths);

    /// <inheritdoc />
    public Task OpenFileInEditorAsync(string depotFile, bool isLocal = false) =>
        _fileOpenService.OpenFileInEditorAsync(depotFile, isLocal);

    /// <inheritdoc />
    public Task OpenLocalPathInEditorAsync(string localPath) =>
        _fileOpenService.OpenLocalPathInEditorAsync(localPath);

    /// <inheritdoc />
    public Task OpenFolderInExplorerAsync(string localPath) =>
        _fileOpenService.OpenFolderInExplorerAsync(localPath);

    /// <inheritdoc />
    public Task ShowDiffRequestAsync(DiffRequest request) =>
        _diffCoordinatorService.ShowDiffRequestAsync(request, usePreviewTab: false);

    /// <inheritdoc />
    public Task ShowBlameAsync(BlameRequest request) =>
        _toolNavigationService.ShowBlameAsync(request);

    /// <inheritdoc />
    public Task OpenDiffRequestInNewTabAsync(DiffRequest request) =>
        _diffCoordinatorService.ShowDiffRequestAsync(request, usePreviewTab: false);

    /// <inheritdoc />
    public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) =>
        _diffCoordinatorService.ShowExplicitDiffAsync(leftSpec, rightSpec, openInNewWindow);

    /// <inheritdoc />
    public Task DiffAgainstWorkspaceAsync(string depotRevisionSpec) =>
        _diffCoordinatorService.ShowWorkspaceDiffAgainstSpecAsync(depotRevisionSpec);

    /// <inheritdoc />
    public Task ShowInNavigatorAsync(string depotFile) =>
        _toolNavigationService.ShowInNavigatorAsync(depotFile);

    /// <inheritdoc />
    public Task ShowInHistoryAsync(string depotFile) =>
        _toolNavigationService.ShowInHistoryAsync(depotFile);

    /// <inheritdoc />
    public Task ShowInRevisionGraphAsync(string depotFile) =>
        _toolNavigationService.ShowInRevisionGraphAsync(depotFile);

    /// <inheritdoc />
    public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = true) =>
        _diffCoordinatorService.DiffOpenedFileAgainstShelvedAsync(depotFile, openInNewWindow);

    /// <inheritdoc />
    public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = true) =>
        _diffCoordinatorService.DiffShelvedFileAgainstWorkspaceAsync(depotFile, openInNewWindow);

    /// <inheritdoc />
    public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = true) =>
        _diffCoordinatorService.DiffShelvedFileAgainstHaveRevisionAsync(depotFile, openInNewWindow);

    /// <inheritdoc />
    public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = true) =>
        _diffCoordinatorService.DiffShelvedFileAgainstHeadRevisionAsync(depotFile, openInNewWindow);

    /// <inheritdoc />
    public Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
        _resolveWorkflowService.ShowResolveToolForFilesAsync(depotFiles, changeId);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotFiles) =>
        _pathResolutionService.GetLocalPathsAsync(depotFiles);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths) =>
        _pathResolutionService.GetDepotPathsAsync(localPaths);

    /// <inheritdoc />
    public Task AddFileBookmarkAsync(string depotPath) =>
        _bookmarkWorkflowService.AddFileBookmarkAsync(depotPath);

    /// <inheritdoc />
    public Task AddFolderBookmarkAsync(string depotPath) =>
        _bookmarkWorkflowService.AddFolderBookmarkAsync(depotPath);

    /// <inheritdoc />
    public Task AddChangelistBookmarkAsync(string changeNumber) =>
        _bookmarkWorkflowService.AddChangelistBookmarkAsync(changeNumber);

    /// <inheritdoc />
    public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) =>
        _diffCoordinatorService.DiffAgainstLatestRevisionAsync(depotFile, openInNewWindow);

    /// <inheritdoc />
    public Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths) =>
        _syncWorkflowService.SyncToHeadAsync(paths);

    /// <inheritdoc />
    public Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths) =>
        _syncWorkflowService.SyncOpenedFilesToHeadAsync(paths);

    /// <inheritdoc />
    public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) =>
        _syncWorkflowService.RemoveFromWorkspaceAsync(depotPaths);

    /// <inheritdoc />
    public Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null) =>
        _pendingFileWorkflowService.MarkForAddAsync(localPaths, changeId);

    /// <inheritdoc />
    public Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null) =>
        _pendingFileWorkflowService.MarkForDeleteAsync(depotPaths, changeId);

    /// <inheritdoc />
    public Task ShowInSwarmAsync(string depotPath) =>
        _toolNavigationService.ShowInSwarmAsync(depotPath);

    /// <inheritdoc />
    public Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) =>
        _syncWorkflowService.ShowGetRevisionDialogAsync(paths, isFromHistory, historyChangeId);

    /// <inheritdoc />
    public Task ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null) =>
        _reconcileWorkflowService.ShowReconcileDialogAsync(localPaths, preferredChangeId);

    /// <inheritdoc />
    public Task ShowTagWithLabelForDepotPathsAsync(IReadOnlyList<string> depotPaths, bool workspaceRevisions) =>
        _labelWorkflowService.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = workspaceRevisions
                ? "Pending opened file selection"
                : "Navigator selection",
            FileSpecs = depotPaths,
            AllowedOperations = workspaceRevisions
                ? [LabelTagOperationKind.TagWorkspaceRevisions, LabelTagOperationKind.TagHeadRevisions, LabelTagOperationKind.RemoveSelectedFilesFromLabel]
                : [LabelTagOperationKind.TagHeadRevisions, LabelTagOperationKind.RemoveSelectedFilesFromLabel],
            DefaultOperation = workspaceRevisions
                ? LabelTagOperationKind.TagWorkspaceRevisions
                : LabelTagOperationKind.TagHeadRevisions
        });

    /// <inheritdoc />
    public Task ShowTagWithLabelForRevisionSpecsAsync(IReadOnlyList<string> revisionSpecs) =>
        _labelWorkflowService.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = "History file revision selection",
            FileSpecs = revisionSpecs,
            AllowedOperations = [LabelTagOperationKind.TagExactRevisions, LabelTagOperationKind.RemoveSelectedFilesFromLabel],
            DefaultOperation = LabelTagOperationKind.TagExactRevisions
        });

    /// <inheritdoc />
    public async Task ShowTagWithLabelForSubmittedChangeAsync(string changeId)
    {
        IReadOnlyList<DescribeRecord> describe = await _perforceService.DescribeAsync([changeId], int.MaxValue);
        IReadOnlyList<string> fileSpecs = describe
            .SelectMany(record => record.Files)
            .Where(file => !string.IsNullOrWhiteSpace(file.DepotFile) && !string.IsNullOrWhiteSpace(file.Rev))
            .Select(file => $"{file.DepotFile}@{changeId},{changeId}")
            .Distinct(System.StringComparer.OrdinalIgnoreCase)
            .ToList();

        await _labelWorkflowService.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = $"History changelist {changeId}",
            FileSpecs = fileSpecs,
            AllowedOperations = [LabelTagOperationKind.TagSubmittedChangelistFiles, LabelTagOperationKind.RemoveSelectedFilesFromLabel],
            DefaultOperation = LabelTagOperationKind.TagSubmittedChangelistFiles
        });
    }

    /// <inheritdoc />
    public Task ShowTagWithLabelForSubmittedFilesAsync(IReadOnlyList<DescribeFile> files)
    {
        IReadOnlyList<string> fileSpecs = files
            .Where(file => !string.IsNullOrWhiteSpace(file.DepotFile) && !string.IsNullOrWhiteSpace(file.Rev))
            .Select(file => $"{file.DepotFile}#{file.Rev}")
            .Distinct(System.StringComparer.OrdinalIgnoreCase)
            .ToList();

        return _labelWorkflowService.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = "Submitted change file selection",
            FileSpecs = fileSpecs,
            AllowedOperations = [LabelTagOperationKind.TagExactRevisions, LabelTagOperationKind.RemoveSelectedFilesFromLabel],
            DefaultOperation = LabelTagOperationKind.TagExactRevisions
        });
    }
}
