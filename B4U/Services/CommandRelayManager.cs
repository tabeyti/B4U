using DynamicData;
using B4U.Configuration;
using B4U.Core.Common;
using B4U.Extensions;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using ReactiveUI;
using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace B4U.Services;

public class CommandRelayManager : IFileContextMenuCommandRelay
{
    private readonly ILogger _logger;
    private readonly AppState _appState;
    private readonly PerforceService _perforceService;
    private readonly ConnectionManager _connectionManager;
    private readonly SearchToolViewModel _searchToolViewModel;
    private readonly HistoryToolViewModel _historyToolViewModel;
    private readonly WorkspacesToolViewModel _workspacesToolViewModel;
    private readonly UsersToolViewModel _usersToolViewModel;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly ResolveToolViewModel _resolveToolViewModel;
    private readonly DockFactory _dockFactory;
    private readonly HeaderStatusViewModel _headerStatusViewModel;
    private readonly PendingViewModel _pendingViewModel;
    private readonly OpenedFilesGridViewModel _openedFilesGridViewModel;
    private readonly ShelvedFilesGridViewModel _shelvedFilesGridViewModel;
    private readonly ProgressQueueViewModel _progressQueue;
    private readonly INotificationService _notificationService;
    private readonly ICommandLogService _commandLogService;
    private readonly ISwarmService _swarmService;
    private readonly IFileOperationService _fileOperationService;
    private readonly IChangeGroupService _changeGroupService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IBookmarkService _bookmarkService;
    private readonly UserSettings _userSettings;
    private bool _isInitializing;

    #region Construction and Initialization
    public CommandRelayManager(
        ILogger logger,
        AppState appState,
        PerforceService perforceService,
        ConnectionManager connectionManager,
        SearchToolViewModel searchToolViewModel,
        HistoryToolViewModel historyToolViewModel,
        WorkspacesToolViewModel workspacesToolViewModel,
        UsersToolViewModel usersToolViewModel,
        ResolveToolViewModel resolveToolViewModel,
        DockFactory dockFactory,
        HeaderStatusViewModel headerStatusViewModel,
        ProgressQueueViewModel progressQueueViewModel,
        OpenedFilesGridViewModel openedFilesGridViewModel,
        ShelvedFilesGridViewModel shelvedFilesGridViewModel,
        INotificationService notificationService,
        ICommandLogService commandLogService,
        ISwarmService swarmService,
        IFileOperationService fileOperationService,
        IChangeGroupService changeGroupService,
        IDiffCoordinatorService diffCoordinatorService,
        IRefreshCoordinator refreshCoordinator,
        IBookmarkService bookmarkService,
        NavToolViewModel navToolViewModel,
        PendingViewModel pendingViewModel,
        UserSettings userSettings)
    {
        _logger = logger;
        _appState = appState;
        _perforceService = perforceService;
        _connectionManager = connectionManager;
        _searchToolViewModel = searchToolViewModel;
        _historyToolViewModel = historyToolViewModel;
        _workspacesToolViewModel = workspacesToolViewModel;
        _usersToolViewModel = usersToolViewModel;
        _resolveToolViewModel = resolveToolViewModel;
        _dockFactory = dockFactory;
        _navToolViewModel = navToolViewModel;
        _progressQueue = progressQueueViewModel;
        _notificationService = notificationService;
        _headerStatusViewModel = headerStatusViewModel;
        _pendingViewModel = pendingViewModel;
        _openedFilesGridViewModel = openedFilesGridViewModel;
        _shelvedFilesGridViewModel = shelvedFilesGridViewModel;
        _userSettings = userSettings;
        _commandLogService = commandLogService;
        _swarmService = swarmService;
        _fileOperationService = fileOperationService;
        _changeGroupService = changeGroupService;
        _diffCoordinatorService = diffCoordinatorService;
        _refreshCoordinator = refreshCoordinator;
        _bookmarkService = bookmarkService;

        // Subscribe to state changes
        _appState.WhenAnyValue(vm => vm.ActiveOpenInEditorFileRecord).Subscribe((r) => OnDepotFileOpen(r));
        // NOTE: Removed automatic diff preview on file selection.
        // Diffs are now triggered explicitly via double-click or context menu.
        // SHIFT+click can be used for preview mode via TreeDataGridDoubleTapDiffBehavior.
        _connectionManager.WhenAnyValue(cm => cm.ActiveConnection)
            .Subscribe(_ => OnConnectionVersionChanged());

        _workspacesToolViewModel.WorkspaceSwitchRequested += OnWorkspaceSwitchRequestedAsync;

        _ = Initialize();
    }

    private async Task Initialize()
    {
        _isInitializing = true;
        try
        {
            await _connectionManager.InitializeAsync();
            if (_connectionManager.ActiveConnection == null)
            {
                _logger.Information("No active Perforce connection configured at startup");
                return;
            }

            var pendingViewTask = _pendingViewModel.Initialize();
            var depotTreeTask = _navToolViewModel.Initialize();
            await Task.WhenAll(pendingViewTask, depotTreeTask);
        }
        finally
        {
            _isInitializing = false;
        }
    }

    /// <summary>
    /// Delete all shelved files from a specific changelist.
    /// </summary>
    public Task<CommandResult> DeleteAllShelvedFilesInChangeAsync(string changeId) =>
        _fileOperationService.DeleteAllShelvedFilesInChangeAsync(changeId);

    /// <summary>
    /// Shelve all opened files in the specified changelist.
    /// </summary>
    public Task<CommandResult> ShelveAllFilesInChangeAsync(string changeId) =>
        _fileOperationService.ShelveAllFilesInChangeAsync(changeId);

    /// <summary>
    /// Revert all opened files in the specified changelist.
    /// </summary>
    public Task<CommandResult> RevertAllFilesInChangeAsync(string changeId) =>
        _fileOperationService.RevertAllFilesInChangeAsync(changeId);

    /// <summary>
    /// Revert all unchanged files in the specified changelist.
    /// </summary>
    public Task<CommandResult> RevertAllUnchangedFilesInChangeAsync(string changeId) =>
        _fileOperationService.RevertAllUnchangedFilesInChangeAsync(changeId);

    /// <summary>
    /// Delete one or more pending changelists.
    /// </summary>
    public Task<CommandResult> DeleteChangelistsAsync(IReadOnlyList<string> changeIds) =>
        _fileOperationService.DeleteChangelistsAsync(changeIds);
    #endregion

    #region Utilities
    /// <summary>
    /// Activate a dockable tool within its parent dock container.
    /// </summary>
    public static void ActivateDockable(Dock.Model.Core.IDockable dockable)
    {
        if (dockable.Owner is Dock.Model.Core.IDock dock)
        {
            dock.ActiveDockable = dockable;
        }
    }

    private Task ShowDiffAsync(FileDiff diff, bool openInNewWindow = false) =>
        _diffCoordinatorService.ShowDiffAsync(diff, openInNewWindow);

    public Task ShowDiffRequestAsync(DiffRequest request)
    {
        var diffTool = _dockFactory.GetDiffTool();
        ActivateDockable(diffTool);
        return _diffCoordinatorService.ShowDiffRequestAsync(request, usePreviewTab: false);
    }

    public Task ShowBlameAsync(BlameRequest request)
    {
        BlameToolViewModel blameTool = _dockFactory.GetBlameTool();
        ActivateDockable(blameTool);
        return blameTool.OpenRequestAsSnapshotAsync(request);
    }

    public Task OpenDiffRequestInNewTabAsync(DiffRequest request)
    {
        var diffTool = _dockFactory.GetDiffTool();
        ActivateDockable(diffTool);
        return _diffCoordinatorService.ShowDiffRequestAsync(request, usePreviewTab: false);
    }

    public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) =>
        _diffCoordinatorService.ShowExplicitDiffAsync(leftSpec, rightSpec, openInNewWindow);

    /// <summary>
    /// Opens multiple diff requests as new document tabs.
    /// </summary>
    public async Task OpenDiffRequestsInNewTabsAsync(IReadOnlyList<DiffRequest> requests)
    {
        if (requests.Count == 0) return;

        var diffTool = _dockFactory.GetDiffTool();
        ActivateDockable(diffTool);

        foreach (var request in requests)
        {
            await _diffCoordinatorService.ShowDiffRequestAsync(request, usePreviewTab: false);
        }
    }

    /// <summary>
    /// Queues a diff request for the live preview document (Shift+click behavior).
    /// </summary>
    public void QueueDiffPreview(DiffRequest request)
    {
        var diffTool = _dockFactory.GetDiffTool();
        ActivateDockable(diffTool);
        _ = _diffCoordinatorService.ShowDiffRequestAsync(request, usePreviewTab: true);
    }
    #endregion

    #region Event handlers

    private void OnDepotFileOpen(FStatRecord? fileRecord)
    {
        if (null == fileRecord) return;

        _progressQueue.EnqueueProgressItem(fileRecord, async (fr, pvm) =>
        {
            string tempPath = Path.Combine(Path.GetTempPath(), Path.GetFileName(fr.Path));
            try
            {
                // Stream the content to a temp directory
                await _perforceService.PrintAsync(fr.Path, tempPath, pvm.TransferProgress, fr.FileSize, pvm.CancellationToken);

                // Open the file
                Util.OpenFile(tempPath);

                await _notificationService.NotifySuccess("", $"Opened {fr.Path}");
            }
            catch (TaskCanceledException) { }
            catch (Exception ex)
            {
                await _notificationService.NotifyError(ex, "Failed to download and open file");
            }
            finally
            {
            }
        },
        title: $"Opening {Path.GetFileName(fileRecord.Path)}",
        details: fileRecord.Path);
    }

    private async void OnConnectionVersionChanged()
    {
        try
        {
            if (_isInitializing)
            {
                return;
            }

            await ClearConnectionScopedStateAsync();

            if (_connectionManager.ActiveConnection == null)
            {
                return;
            }

            await _pendingViewModel.Initialize();
            await _navToolViewModel.Initialize();
            await _usersToolViewModel.OnConnectionChangedAsync();
            await _workspacesToolViewModel.OnConnectionChangedAsync();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error refreshing after connection change");
        }
    }

    /// <summary>
    /// Handles workspace switch requests. Refreshes all workspace-dependent tools.
    /// </summary>
    private async Task OnWorkspaceSwitchRequestedAsync(string newWorkspace)
    {
        try
        {
            _logger.Information("Workspace switched to {Workspace}, refreshing dependent tools", newWorkspace);

            _appState.CurrentDepotPath = "/";
            _appState.CurrentLocalPath = string.Empty;
            _appState.ActiveFileRecord = null;
            _appState.ActiveChangeRecord = null;
            _appState.ActiveDescribeFile = null;
            _appState.ActiveOpenInEditorFileRecord = null;
            _appState.ActiveOpenedChangeFilePath = null;
            await _pendingViewModel.Initialize();
            await _navToolViewModel.Initialize();

            _historyToolViewModel.ResetForConnectionChange();
            _searchToolViewModel.ResetForConnectionChange();
            _dockFactory.ResetConnectionScopedTools();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error refreshing after workspace switch to {Workspace}", newWorkspace);
        }
    }

    private async Task ClearConnectionScopedStateAsync()
    {
        _appState.ActiveChangeRecord = null;
        _appState.ActiveDescribeFile = null;
        _appState.ActiveFileRecord = null;
        _appState.ActiveOpenInEditorFileRecord = null;
        _appState.ActiveOpenedChangeFilePath = null;
        _appState.CurrentDepotPath = string.Empty;
        _appState.CurrentLocalPath = string.Empty;
        _historyToolViewModel.ResetForConnectionChange();
        _searchToolViewModel.ResetForConnectionChange();
        _pendingViewModel.ResetForConnectionChange();
        _usersToolViewModel.ResetForConnectionChange();
        _workspacesToolViewModel.ResetForConnectionChange();
        _dockFactory.ResetConnectionScopedTools();

        _commandLogService.Clear();
        await _swarmService.ResetForConnectionChangeAsync();
    }
    #endregion

    #region Generic Commands (usable from drag/drop, menus, etc.)

    /// <summary>
    /// Shelves the specified depot files into the given change.
    /// When no change is supplied, prompts for a pending changelist target.
    /// </summary>
    public async Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
    {
        string? resolvedChangeId = changeId;
        if (string.IsNullOrWhiteSpace(resolvedChangeId))
        {
            resolvedChangeId = await PickPendingChangelistAsync(
                "Shelve Into Changelist",
                "Shelve",
                GetSelectedPendingChangeId());

            if (string.IsNullOrWhiteSpace(resolvedChangeId))
            {
                return new CommandResult
                {
                    Success = false,
                    Message = "Shelve cancelled"
                };
            }
        }

        return await _fileOperationService.ShelveFilesAsync(depotFiles, resolvedChangeId);
    }

    /// <summary>
    /// Unshelves files from the source changelist into the target changelist.
    /// When the target changelist is not supplied, prompts for a pending changelist target.
    /// </summary>
    public async Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null)
    {
        string? currentChangeId = GetSelectedPendingChangeId();
        string? resolvedSourceChangeId = sourceChangeId ?? currentChangeId;
        string? resolvedTargetChangeId = targetChangeId;

        if (string.IsNullOrWhiteSpace(resolvedTargetChangeId))
        {
            resolvedTargetChangeId = await PickPendingChangelistAsync(
                "Unshelve Into Changelist",
                "Unshelve",
                currentChangeId ?? resolvedSourceChangeId);

            if (string.IsNullOrWhiteSpace(resolvedTargetChangeId))
            {
                return new CommandResult
                {
                    Success = false,
                    Message = "Unshelve cancelled"
                };
            }
        }

        if (string.IsNullOrWhiteSpace(resolvedSourceChangeId))
        {
            return new CommandResult
            {
                Success = false,
                Message = "Select a pending changelist to unshelve from."
            };
        }

        return await _fileOperationService.UnshelveFilesAsync(
            depotFiles,
            resolvedSourceChangeId,
            resolvedTargetChangeId);
    }

    /// <summary>
    /// Revert one or more opened files.
    /// </summary>
    public Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles) =>
        _fileOperationService.RevertFilesAsync(depotFiles);

    /// <summary>
    /// Checkout one or more depot files/directories (p4 edit).
    /// Directory paths should be provided as depot wildcards (for example: //depot/path/...).
    /// </summary>
    public Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null) =>
        _fileOperationService.CheckoutFilesAsync(depotPaths, changeId);

    /// <summary>
    /// Returns the currently selected pending changelist id, if any.
    /// </summary>
    public string? GetSelectedPendingChangeId() =>
        _fileOperationService.GetSelectedPendingChangeId();

    private async Task<string?> PickPendingChangelistAsync(
        string title,
        string confirmText,
        string? preferredChangeId = null)
    {
        if (Splat.Locator.Current.GetService(typeof(IDialogService)) is not IDialogService dialogService)
        {
            _logger.Error("DialogService not available for pending changelist picker");
            return null;
        }

        PendingChangelistPickerResult? result = await dialogService.ShowPendingChangelistPickerAsync(
            new PendingChangelistPickerRequest
            {
                PreferredChangeId = preferredChangeId,
                ConfirmText = confirmText,
                AllowCreate = true,
                IncludeDefault = true
            });

        return result?.SelectedChangeId;
    }

    /// <summary>
    /// Delete shelved files from a specific changelist.
    /// </summary>
    public Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
        _fileOperationService.DeleteShelvedFilesAsync(depotFiles, changeId);

    /// <summary>
    /// Open a file in the user's default editor using system defaults.
    /// For local files, opens directly. For depot files, uses p4 print to temp location first.
    /// </summary>
    public async Task OpenFileInEditorAsync(string depotFile, bool isLocal = false)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Open File");
            return;
        }

        try
        {
            string fileToOpen;

            if (isLocal)
            {
                // For opened files, we can open the local file directly
                // First get the local path via fstat
                var fstatResults = await _perforceService.FstatAsync(depotFile);
                if (fstatResults.Count == 0 || string.IsNullOrWhiteSpace(fstatResults[0].Path))
                {
                    await _notificationService.NotifyError("Could not resolve local file path", "Open File");
                    return;
                }
                fileToOpen = fstatResults[0].Path!;
            }
            else
            {
                // For shelved/depot files, print to temp location
                string tempPath = Path.Combine(Path.GetTempPath(), Path.GetFileName(depotFile));
                
                // Get file size for progress
                var fstatResults = await _perforceService.FstatAsync(depotFile);
                long fileSize = fstatResults.Count > 0 ? fstatResults[0].FileSize : 0;

                await _perforceService.PrintAsync(depotFile, tempPath, null, fileSize);
                fileToOpen = tempPath;
            }

            // Open the file with system default
            Util.OpenFile(fileToOpen);
            await _notificationService.NotifySuccess(string.Empty, $"Opened {Path.GetFileName(depotFile)}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open file {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Failed to open file");
        }
    }

    /// <summary>
    /// Open a local workspace file with the system default handler.
    /// </summary>
    public async Task OpenLocalPathInEditorAsync(string localPath)
    {
        if (string.IsNullOrWhiteSpace(localPath))
        {
            await _notificationService.NotifyWarning("No local file specified", "Open File");
            return;
        }

        try
        {
            if (!File.Exists(localPath))
            {
                await _notificationService.NotifyWarning($"Could not find file: {localPath}", "Open File");
                return;
            }

            Util.OpenFile(localPath);
            await _notificationService.NotifySuccess(string.Empty, $"Opened {Path.GetFileName(localPath)}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open local file {LocalPath}", localPath);
            await _notificationService.NotifyError(ex, "Failed to open file");
        }
    }

    /// <summary>
    /// Activate the Navigator tool and navigate/select the specified depot file.
    /// </summary>
    public async Task ShowInNavigatorAsync(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Show in Navigator");
            return;
        }

        try
        {
            var fstatResults = await _perforceService.FstatAsync(depotFile);
            var fileRecord = fstatResults.FirstOrDefault();
            if (fileRecord == null)
            {
                await _notificationService.NotifyWarning($"Could not find file: {depotFile}", "Show in Navigator");
                return;
            }

            _dockFactory.ShowTool(_navToolViewModel);

            _appState.CurrentDepotPath = fileRecord.DepotFile;
            _appState.ActiveFileRecord = fileRecord;

        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show file in navigator: {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Failed to show file in navigator");
        }
    }

    /// <summary>
    /// Activate the History tool and load change history for the specified depot file.
    /// </summary>
    public async Task ShowInHistoryAsync(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Show in History");
            return;
        }

        try
        {
            var fstatResults = await _perforceService.FstatAsync(depotFile);
            var fileRecord = fstatResults.FirstOrDefault();
            if (fileRecord == null)
            {
                await _notificationService.NotifyWarning($"Could not find file: {depotFile}", "Show in History");
                return;
            }

            _appState.ActiveFileRecord = fileRecord;

            _dockFactory.ShowTool(_historyToolViewModel);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show file in history: {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Failed to show file in history");
        }
    }

    /// <summary>
    /// Open the selected depot file in Swarm's file browser.
    /// </summary>
    public async Task ShowInSwarmAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            await _notificationService.NotifyWarning("No path specified", "Show In Swarm");
            return;
        }

        if (!_swarmService.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured.", "Show In Swarm");
            return;
        }

        _swarmService.OpenFileInBrowser(depotPath);
    }

    /// <summary>
    /// Activate the History tool and load submitted change history for the specified user.
    /// </summary>
    public async Task ShowUserInHistoryAsync(string user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            await _notificationService.NotifyWarning("No user specified", "Show in History");
            return;
        }

        try
        {
            Func<Task<IReadOnlyList<ChangeRecord>>> loadHistoryAsync = () =>
                _perforceService.GetRecentChangesByUser(user, _historyToolViewModel.EffectiveMaxResults);
            IReadOnlyList<ChangeRecord> changes = await loadHistoryAsync();

            _appState.ActiveFileRecord = null;
            _appState.ActiveChangeRecord = null;
            await _historyToolViewModel.ShowChangelistResultsAsync(changes, loadHistoryAsync);

            _dockFactory.ShowTool(_historyToolViewModel);

            if (changes.Count == 0)
            {
                await _notificationService.NotifyInfo($"No submitted changes found for '{user}'.", "Show in History");
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show history for user: {User}", user);
            await _notificationService.NotifyError(ex, "Failed to show user history");
        }
    }

    /// <summary>
    /// Activate the Workspace tool and load workspaces for the specified user.
    /// </summary>
    public async Task ShowUserInWorkspacesAsync(string user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            await _notificationService.NotifyWarning("No user specified", "Show In: Workspaces");
            return;
        }

        try
        {
            _dockFactory.ShowTool(_workspacesToolViewModel);
            await _workspacesToolViewModel.ShowForUserAsync(user);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show workspaces for user: {User}", user);
            await _notificationService.NotifyError(ex, "Failed to show user workspaces");
        }
    }

    /// <summary>
    /// Activate the Users tool and filter to the specified user.
    /// </summary>
    public async Task ShowUserInUsersAsync(string user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            await _notificationService.NotifyWarning("No user specified", "Show In: Users");
            return;
        }

        try
        {
            _dockFactory.ShowTool(_usersToolViewModel);
            await _usersToolViewModel.ShowForUserAsync(user);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show user in users tool: {User}", user);
            await _notificationService.NotifyError(ex, "Failed to show user");
        }
    }

    /// <summary>
    /// Show workspace details in read-only mode for the specified workspace.
    /// </summary>
    public async Task ShowWorkspaceDetailsAsync(string workspace)
    {
        if (string.IsNullOrWhiteSpace(workspace))
        {
            await _notificationService.NotifyWarning("No workspace specified", "Workspace");
            return;
        }

        try
        {
            await _workspacesToolViewModel.ShowWorkspaceDetailsAsync(workspace, readOnly: true);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show workspace details for {Workspace}", workspace);
            await _notificationService.NotifyError(ex, "Failed to show workspace details");
        }
    }

    /// <summary>
    /// Diff an opened workspace file against its shelved revision in the currently selected pending changelist.
    /// </summary>
    public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) =>
        _diffCoordinatorService.DiffOpenedFileAgainstShelvedAsync(depotFile, openInNewWindow);

    /// <summary>
    /// Diff a shelved file against the current workspace file content.
    /// </summary>
    public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) =>
        _diffCoordinatorService.DiffShelvedFileAgainstWorkspaceAsync(depotFile, openInNewWindow);

    /// <summary>
    /// Diff a shelved file against the have/base revision.
    /// </summary>
    public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) =>
        _diffCoordinatorService.DiffShelvedFileAgainstHaveRevisionAsync(depotFile, openInNewWindow);

    /// <summary>
    /// Diff a shelved file against the latest head revision.
    /// </summary>
    public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) =>
        _diffCoordinatorService.DiffShelvedFileAgainstHeadRevisionAsync(depotFile, openInNewWindow);

    /// <summary>
    /// Diff a file against the latest (head) revision on the server.
    /// </summary>
    public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) =>
        _diffCoordinatorService.DiffAgainstLatestRevisionAsync(depotFile, openInNewWindow);

    /// <summary>
    /// Opens the resolve tool for one or more depot files.
    /// </summary>
    public async Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
    {
        List<string> files = depotFiles
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (files.Count == 0)
        {
            await _notificationService.NotifyWarning("No unresolved files were provided.", "Resolve");
            return;
        }

        await _resolveToolViewModel.LoadSessionAsync(new ResolveLaunchRequest
        {
            DepotFiles = files,
            ChangeId = changeId,
            SourceLabel = string.IsNullOrWhiteSpace(changeId)
                ? "Resolve Selected Files"
                : $"Resolve CL {changeId}"
        });
        _dockFactory.ShowTool(_resolveToolViewModel);
    }

    /// <summary>
    /// Opens the resolve tool for one or more pending changelists.
    /// </summary>
    public async Task ShowResolveToolForChangesAsync(IReadOnlyList<string> changeIds)
    {
        List<string> normalized = changeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalized.Count == 0)
        {
            await _notificationService.NotifyWarning("No changelists were provided.", "Resolve");
            return;
        }

        var depotFiles = new List<string>();
        foreach (string changeId in normalized)
        {
            IReadOnlyList<FStatRecord> unresolved = await _perforceService.GetUnresolvedFilesInChangeAsync(changeId);
            depotFiles.AddRange(unresolved
                .Select(record => record.DepotFile)
                .Where(path => !string.IsNullOrWhiteSpace(path)));
        }

        depotFiles = depotFiles
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (depotFiles.Count == 0)
        {
            await _notificationService.NotifyWarning("The selected changelists do not have unresolved files.", "Resolve");
            return;
        }

        await _resolveToolViewModel.LoadSessionAsync(new ResolveLaunchRequest
        {
            DepotFiles = depotFiles,
            SourceLabel = normalized.Count == 1
                ? $"Resolve CL {normalized[0]}"
                : $"Resolve {normalized.Count} changelists"
        });
        _dockFactory.ShowTool(_resolveToolViewModel);
    }

    /// <summary>
    /// Get local file paths for the given depot paths using p4 where.
    /// </summary>
    public async Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotFiles)
    {
        if (depotFiles.Count == 0) return [];
        var whereRecords = await _perforceService.WhereAsync(depotFiles);
        return whereRecords
            .Where(r => !string.IsNullOrEmpty(r.Path))
            .Select(r => r.Path)
            .ToList();
    }

    /// <summary>
    /// Get depot file paths for the given local workspace paths using p4 where.
    /// </summary>
    public async Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths)
    {
        if (localPaths.Count == 0) return [];

        var whereRecords = await _perforceService.WhereAsync(localPaths);
        return whereRecords
            .Where(r => !r.Unmap && !string.IsNullOrWhiteSpace(r.DepotFile))
            .Select(r => r.DepotFile)
            .ToList();
    }

    /// <summary>
    /// Move opened files to a specific pending changelist via reopen.
    /// </summary>
    public Task<CommandResult> ReopenFilesToChangeAsync(IReadOnlyList<string> depotFiles, string targetChangeId) =>
        _fileOperationService.ReopenFilesToChangeAsync(depotFiles, targetChangeId);
    #endregion

    #region Refresh helpers
    /// <summary>
    /// Refresh OpenedFiles and ShelvedFiles grids for the provided change id.
    /// </summary>
    public Task RefreshPendingGridsAsync(string changeId) =>
        _refreshCoordinator.RefreshPendingGridsAsync(changeId);

    /// <summary>
    /// Applies all the refresh operations defined in the refresh plan.
    /// Refreshes both opened and shelved files for the specified change IDs.
    /// </summary>
    /// <param name="plan">The refresh plan containing change IDs to refresh, or null if no refresh is needed</param>
    /// <returns>A task representing the asynchronous refresh operation</returns>
    public Task ApplyRefreshPlanAsync(RefreshPlan? plan) =>
        _refreshCoordinator.ApplyRefreshPlanAsync(plan);
    #endregion

    #region Submitted Change View
    /// <summary>
    /// Open the Submitted Change view and load the specified change number.
    /// </summary>
    public async Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false)
    {
        if (string.IsNullOrWhiteSpace(changeNumber))
        {
            await _notificationService.NotifyWarning("No change number specified");
            return;
        }

        ChangeDetailsToolViewModel changeDetailsTool = _dockFactory.GetChangeDetailsTool();
        ActivateDockable(changeDetailsTool);

        if (bindToSingleInstance)
        {
            await changeDetailsTool.ShowPreviewAsync(changeNumber);
            return;
        }

        await changeDetailsTool.OpenSnapshotAsync(changeNumber);
    }

    /// <summary>
    /// Open the Submitted Change view and load from a ChangeRecord.
    /// </summary>
    public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false)
    {
        return OpenSubmittedChangeAsync(changeRecord.Change, bindToSingleInstance);
    }
    #endregion

    #region Change Groups
    /// <summary>
    /// Remove changes from all groups within the current connection, returning them to ungrouped state.
    /// </summary>
    public Task<CommandResult> RemoveChangesFromGroupsAsync(IReadOnlyList<string> changeIds) =>
        _changeGroupService.RemoveChangesFromGroupsAsync(changeIds);

    /// <summary>
    /// Assign the provided pending change IDs into the specified local Change Group.
    /// Enforces: same ConnectionKey as current connection and single-membership across groups.
    /// </summary>
    public Task<CommandResult> AssignChangesToGroupAsync(string groupId, IReadOnlyList<string> changeIds) =>
        _changeGroupService.AssignChangesToGroupAsync(groupId, changeIds);
    #endregion

    #region Bookmarks
    /// <summary>
    /// Add a file bookmark for the specified depot path.
    /// </summary>
    public async Task AddFileBookmarkAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            await _notificationService.NotifyWarning("No file path specified", "Bookmark");
            return;
        }

        try
        {
            if (_bookmarkService.BookmarkExists(depotPath, Models.BookmarkType.File))
            {
                await _notificationService.NotifyInfo("Bookmark already exists for this file", "Bookmark");
                return;
            }

            var bookmark = _bookmarkService.AddFileBookmark(depotPath);
            await _notificationService.NotifySuccess(string.Empty, $"Bookmarked: {bookmark.Name}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to add file bookmark for {DepotPath}", depotPath);
            await _notificationService.NotifyError(ex, "Failed to add bookmark");
        }
    }

    /// <summary>
    /// Add a folder bookmark for the specified depot path.
    /// </summary>
    public async Task AddFolderBookmarkAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            await _notificationService.NotifyWarning("No folder path specified", "Bookmark");
            return;
        }

        try
        {
            if (_bookmarkService.BookmarkExists(depotPath, Models.BookmarkType.Folder))
            {
                await _notificationService.NotifyInfo("Bookmark already exists for this folder", "Bookmark");
                return;
            }

            var bookmark = _bookmarkService.AddFolderBookmark(depotPath);
            await _notificationService.NotifySuccess(string.Empty, $"Bookmarked: {bookmark.Name}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to add folder bookmark for {DepotPath}", depotPath);
            await _notificationService.NotifyError(ex, "Failed to add bookmark");
        }
    }

    /// <summary>
    /// Add a changelist bookmark for the specified change number.
    /// </summary>
    public async Task AddChangelistBookmarkAsync(string changeNumber)
    {
        if (string.IsNullOrWhiteSpace(changeNumber))
        {
            await _notificationService.NotifyWarning("No changelist specified", "Bookmark");
            return;
        }

        try
        {
            if (_bookmarkService.BookmarkExists(changeNumber, Models.BookmarkType.Changelist))
            {
                await _notificationService.NotifyInfo("Bookmark already exists for this changelist", "Bookmark");
                return;
            }

            var bookmark = _bookmarkService.AddChangelistBookmark(changeNumber);
            await _notificationService.NotifySuccess(string.Empty, $"Bookmarked: {bookmark.Name}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to add changelist bookmark for {ChangeNumber}", changeNumber);
            await _notificationService.NotifyError(ex, "Failed to add bookmark");
        }
    }
    #endregion

    #region File History Operations

    /// <summary>
    /// Sync a specific file revision (e.g., "//depot/file.txt#3").
    /// </summary>
    public async Task SyncFileAsync(string revisionSpec)
    {
        if (string.IsNullOrWhiteSpace(revisionSpec))
        {
            await _notificationService.NotifyWarning("No revision specified");
            return;
        }

        await SyncToRevisionAsync([revisionSpec]);
    }

    /// <summary>
    /// Open the Submitted Change view by change ID (long).
    /// </summary>
    public Task OpenSubmittedChangeByIdAsync(long changeId)
    {
        return OpenSubmittedChangeAsync(changeId.ToString());
    }

    /// <summary>
    /// Diff two file revisions (e.g., "//depot/file.txt#2" vs "//depot/file.txt#3").
    /// </summary>
    public async Task DiffTwoFilesAsync(string leftSpec, string rightSpec)
    {
        if (string.IsNullOrWhiteSpace(leftSpec) || string.IsNullOrWhiteSpace(rightSpec))
        {
            await _notificationService.NotifyWarning("Invalid file specifications for diff");
            return;
        }

        var request = DiffRequest.ForExplicitDiff(leftSpec, rightSpec);
        await OpenDiffRequestInNewTabAsync(request);
    }

    /// <summary>
    /// Diff a depot file revision against the local workspace version.
    /// </summary>
    public async Task DiffAgainstWorkspaceAsync(string depotRevisionSpec)
    {
        if (string.IsNullOrWhiteSpace(depotRevisionSpec))
        {
            await _notificationService.NotifyWarning("No file specified for diff");
            return;
        }
        await _diffCoordinatorService.ShowWorkspaceDiffAgainstSpecAsync(depotRevisionSpec);
    }

    #endregion

    #region Sync Operations

    /// <summary>
    /// Sync files to head revision with progress tracking.
    /// </summary>
    public async Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No paths specified" };
        }

        _logger.Information("Syncing {Count} path(s) to head", paths.Count);
        return await RunSyncWithProgressAsync(
            paths,
            revision: "#head",
            options: null,
            progressTitle: "Get Latest",
            alreadyCurrentMessage: "Files are already up to date");
    }

    /// <summary>
    /// Removes files from the local workspace by syncing the selected depot paths to revision <c>#0</c>.
    /// </summary>
    public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths)
    {
        return SyncToRevisionAsync(
            depotPaths,
            revision: "#0",
            options: null);
    }

    /// <summary>
    /// Marks local files as open for add by reconciling add candidates only.
    /// </summary>
    public async Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null)
    {
        if (localPaths == null || localPaths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No paths specified" };
        }

        string targetChange = string.IsNullOrWhiteSpace(changeId) ? "default" : changeId;
        string? changeForCommand = string.Equals(targetChange, "default", StringComparison.OrdinalIgnoreCase)
            ? null
            : targetChange;

        try
        {
            string? output = await _perforceService.ReconcileAsync(
                localPaths,
                includeEdits: false,
                includeAdds: true,
                includeDeletes: false,
                useIgnoreFile: true,
                detectMoves: false,
                minimizeDigest: true,
                changeId: changeForCommand,
                parallelism: 4);

            int affectedCount = CountNonEmptyLines(output);
            IReadOnlyList<string> mappedDepotPaths = await GetDepotPathsAsync(localPaths);
            if (mappedDepotPaths.Count > 0)
            {
                await _navToolViewModel.RefreshFileStatusesAsync(mappedDepotPaths);
            }

            return new CommandResult
            {
                Success = true,
                Message = affectedCount == 0
                    ? "No files were marked for add."
                    : $"Marked {affectedCount} file(s) for add.",
                AffectedCount = affectedCount,
                TargetChangeId = targetChange,
                Refresh = new RefreshPlan().AddOpened(targetChange).AddPendingList(targetChange)
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to mark files for add");
            return new CommandResult
            {
                Success = false,
                Message = "Mark for add failed",
                Exception = ex,
                TargetChangeId = targetChange
            };
        }
    }

    /// <summary>
    /// Marks depot files as open for delete.
    /// </summary>
    public async Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null)
    {
        if (depotPaths == null || depotPaths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No paths specified" };
        }

        string targetChange = string.IsNullOrWhiteSpace(changeId) ? "default" : changeId;
        string? changeForCommand = string.Equals(targetChange, "default", StringComparison.OrdinalIgnoreCase)
            ? null
            : targetChange;

        try
        {
            string? output = await _perforceService.DeleteAsync(depotPaths, changeForCommand);
            int affectedCount = CountNonEmptyLines(output);

            await _navToolViewModel.RefreshFileStatusesAsync(depotPaths);

            return new CommandResult
            {
                Success = true,
                Message = affectedCount == 0
                    ? "No files were marked for delete."
                    : $"Marked {affectedCount} file(s) for delete.",
                AffectedCount = affectedCount,
                TargetChangeId = targetChange,
                Refresh = new RefreshPlan().AddOpened(targetChange).AddPendingList(targetChange)
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to mark files for delete");
            return new CommandResult
            {
                Success = false,
                Message = "Mark for delete failed",
                Exception = ex,
                TargetChangeId = targetChange
            };
        }
    }

    /// <summary>
    /// Sync files to specific revision with options.
    /// </summary>
    public async Task<CommandResult> SyncToRevisionAsync(
        IReadOnlyList<string> paths,
        string? revision = null,
        Perforce.Models.SyncOptions? options = null)
    {
        if (paths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No paths specified" };
        }

        _logger.Information("Syncing {Count} path(s) to revision {Revision}", paths.Count, revision ?? "head");
        return await RunSyncWithProgressAsync(
            paths,
            revision,
            options,
            progressTitle: "Sync Revision",
            alreadyCurrentMessage: "Files are already at the specified revision");
    }

    private Task<CommandResult> RunSyncWithProgressAsync(
        IReadOnlyList<string> paths,
        string? revision,
        Perforce.Models.SyncOptions? options,
        string progressTitle,
        string alreadyCurrentMessage)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        _progressQueue.EnqueueProgressItem(paths.ToList(), async (queuedPaths, progressViewModel) =>
        {
            try
            {
                progressViewModel.Start(progressTitle, "Scanning for files to sync...", indeterminate: true);

                Perforce.Models.SyncOptions executionOptions = options is null
                    ? new Perforce.Models.SyncOptions()
                    : new Perforce.Models.SyncOptions
                    {
                        Force = options.Force,
                        SafeUpdate = options.SafeUpdate,
                        ChangelistFilter = options.ChangelistFilter,
                        Preview = false
                    };

                SyncPreviewSummary previewSummary = await _perforceService.GetSyncPreviewSummaryAsync(
                    queuedPaths,
                    revision,
                    executionOptions,
                    progressViewModel.CancellationToken);

                _logger.Debug(
                    "Sync preview summary: total={TotalFiles} transfer={TransferFiles} delete={DeleteFiles} bytes={TotalBytes}",
                    previewSummary.TotalFiles,
                    previewSummary.TransferFiles,
                    previewSummary.DeleteFiles,
                    previewSummary.TotalTransferBytes);

                if (previewSummary.TotalFiles == 0)
                {
                    await _notificationService.NotifyInfo(alreadyCurrentMessage);
                    taskSource.TrySetResult(new CommandResult { Success = true, Message = alreadyCurrentMessage });
                    return;
                }

                // Use decoupled accumulator pattern: native callbacks update accumulator on worker thread,
                // UI timer samples it periodically. This prevents UI thread flooding from high-frequency
                // native progress callbacks (e.g., one per deleted file).
                var accumulator = new Perforce.Models.SyncProgressAccumulator();
                accumulator.SeedTotals(
                    previewSummary.TotalFiles,
                    previewSummary.TotalTransferBytes,
                    $"Sync plan ready: {previewSummary.TotalFiles} file(s)");

                // Push seeded totals immediately so the first visible state has operation totals.
                ApplySyncProgress(progressViewModel, accumulator.GetSnapshot());

                long lastVersion = -1;
                Perforce.Models.SyncPhase? lastPhase = null;

                // UI sampling timer - runs on UI thread, reads accumulator snapshot
                const int SampleIntervalMs = 100; // 10 samples/sec
                using var samplingTimer = new System.Timers.Timer(SampleIntervalMs);
                samplingTimer.AutoReset = true;
                samplingTimer.Elapsed += (_, _) =>
                {
                    // Check if accumulator changed
                    long currentVersion = accumulator.Version;
                    if (currentVersion == lastVersion)
                        return;

                    lastVersion = currentVersion;
                    var snapshot = accumulator.GetSnapshot();

                    // Marshal to UI thread for property updates
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        bool phaseChanged = snapshot.Phase != lastPhase;
                        lastPhase = snapshot.Phase;

                        ApplySyncProgress(progressViewModel, snapshot);

                        if (phaseChanged)
                        {
                            _logger.Debug("Sync phase changed to {Phase}", snapshot.Phase);
                        }

                        _logger.Debug(
                            "Sync progress (sampled): {Phase} - {Completed}/{Total} bytes {BytesTransferred}/{BytesTotal}",
                            snapshot.Phase,
                            snapshot.FilesCompleted,
                            snapshot.FilesTotal,
                            snapshot.BytesTransferred,
                            snapshot.BytesTotal);
                    });
                };
                samplingTimer.Start();

                // Run sync with accumulator - native callbacks stay on worker thread
                IReadOnlyList<SyncRecord> results;
                try
                {
                    results = await _perforceService
                        .SyncWithAccumulatorAsync(
                            queuedPaths,
                            revision,
                            executionOptions,
                            accumulator,
                            progressViewModel.CancellationToken,
                            previewSummary);
                }
                finally
                {
                    samplingTimer.Stop();
                }

                // Final UI update with completed state
                var finalSnapshot = accumulator.GetSnapshot();
                ApplySyncProgress(progressViewModel, finalSnapshot);
                _logger.Debug(
                    "Sync finished with final snapshot {Phase} - {Completed}/{Total} bytes {BytesTransferred}/{BytesTotal}",
                    finalSnapshot.Phase,
                    finalSnapshot.FilesCompleted,
                    finalSnapshot.FilesTotal,
                    finalSnapshot.BytesTransferred,
                    finalSnapshot.BytesTotal);

                if (results.Count == 0)
                {
                    await _notificationService.NotifyInfo(alreadyCurrentMessage);
                    taskSource.TrySetResult(new CommandResult { Success = true, Message = alreadyCurrentMessage });
                    return;
                }

                await RefreshAfterSyncAsync(results);

                await _notificationService.NotifySuccess($"Synced {results.Count} file(s)");
                taskSource.TrySetResult(new CommandResult
                {
                    Success = true,
                    Message = $"Synced {results.Count} files",
                    AffectedCount = results.Count
                });
            }
            catch (OperationCanceledException)
            {
                _logger.Information("Sync operation cancelled by user");
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = "Sync cancelled"
                });
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Sync operation failed");
                await _notificationService.NotifyError(ex, "Sync failed");
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = ex.Message,
                    Exception = ex
                });
            }
            finally
            {
                progressViewModel.Stop();
            }
        },
        title: progressTitle,
        details: BuildQueuedPathSummary(paths));

        return taskSource.Task;
    }

    private static string BuildQueuedPathSummary(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return "No paths queued";
        }

        return paths.Count == 1
            ? paths[0]
            : $"{paths.Count} paths queued";
    }

    private static void ApplySyncProgress(ProgressViewModel progressViewModel, Perforce.Models.SyncProgress syncUpdate)
    {
        bool isIndeterminate = syncUpdate.BytesTotal <= 0 && syncUpdate.FilesTotal <= 0;

        progressViewModel.Title = BuildSyncProgressTitle(syncUpdate);
        progressViewModel.Details = BuildSyncProgressDetails(syncUpdate);
        progressViewModel.Indeterminate = isIndeterminate;
        progressViewModel.Transferring = !isIndeterminate;

        if (isIndeterminate)
        {
            return;
        }

        //if (syncUpdate.BytesTotal > 0)
        //{
        //    long bytesTransferred = Math.Clamp(syncUpdate.BytesTransferred, 0, syncUpdate.BytesTotal);
        //    progressViewModel.TransferProgress.Report((bytesTransferred, syncUpdate.BytesTotal));
        //    return;
        //}

        if (syncUpdate.FilesTotal > 0)
        {
            long percent = (long)Math.Clamp(
                syncUpdate.FilesCompleted * 100.0 / syncUpdate.FilesTotal,
                0,
                100);
            progressViewModel.StandardProgress.Report(percent);
        }
    }

    private static string BuildSyncProgressTitle(Perforce.Models.SyncProgress syncUpdate) =>
        syncUpdate.Phase switch
        {
            Perforce.Models.SyncPhase.Scanning => "Scanning sync targets",
            Perforce.Models.SyncPhase.Deleting when syncUpdate.FilesTotal > 0
                => $"Deleting {syncUpdate.FilesCompleted} of {syncUpdate.FilesTotal} files",
            Perforce.Models.SyncPhase.Transferring when syncUpdate.FilesTotal > 0
                => $"Copying {syncUpdate.FilesCompleted} of {syncUpdate.FilesTotal} files",
            Perforce.Models.SyncPhase.Deleting => "Deleting files",
            Perforce.Models.SyncPhase.Transferring => "Copying files",
            Perforce.Models.SyncPhase.Completed => "Sync complete",
            _ => "Syncing files"
        };

    private static string BuildSyncProgressDetails(Perforce.Models.SyncProgress syncUpdate)
    {
        if (syncUpdate.Phase == Perforce.Models.SyncPhase.Transferring)
        {
            string? transferTarget = !string.IsNullOrWhiteSpace(syncUpdate.CurrentFile)
                ? syncUpdate.CurrentFile
                : syncUpdate.CurrentAction;
            string transferProgress = BuildCurrentFileTransferDetails(syncUpdate);

            if (!string.IsNullOrWhiteSpace(transferTarget) && !string.IsNullOrWhiteSpace(transferProgress))
            {
                return $"{transferTarget} ({transferProgress})";
            }

            if (!string.IsNullOrWhiteSpace(transferTarget))
            {
                return transferTarget;
            }

            if (!string.IsNullOrWhiteSpace(transferProgress))
            {
                return transferProgress;
            }
        }

        if (!string.IsNullOrWhiteSpace(syncUpdate.CurrentFile))
        {
            return syncUpdate.CurrentFile;
        }

        if (!string.IsNullOrWhiteSpace(syncUpdate.CurrentAction))
        {
            return syncUpdate.CurrentAction;
        }

        return syncUpdate.Phase switch
        {
            Perforce.Models.SyncPhase.Scanning when syncUpdate.FilesTotal > 0
                => $"Planned {syncUpdate.FilesTotal} file(s) ({FormatByteCount(syncUpdate.BytesTotal)})",
            Perforce.Models.SyncPhase.Scanning => "Scanning for files to sync...",
            Perforce.Models.SyncPhase.Deleting => "Removing files to be replaced...",
            Perforce.Models.SyncPhase.Transferring => "Transferring files...",
            Perforce.Models.SyncPhase.Completed => "Sync finished",
            _ => string.Empty
        };
    }

    private static string BuildCurrentFileTransferDetails(Perforce.Models.SyncProgress syncUpdate)
    {
        if (syncUpdate.CurrentFileBytesTotal <= 0)
        {
            return string.Empty;
        }

        long transferred = Math.Clamp(syncUpdate.CurrentFileBytesTransferred, 0, syncUpdate.CurrentFileBytesTotal);
        return $"{FormatByteCount(transferred)} / {FormatByteCount(syncUpdate.CurrentFileBytesTotal)}";
    }

    private static string FormatByteCount(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024d && unit < units.Length - 1)
        {
            value /= 1024d;
            unit++;
        }

        return unit == 0 ? $"{value:0} {units[unit]}" : $"{value:0.0} {units[unit]}";
    }

    #endregion

    #region Submit Operations

    /// <summary>
    /// Confirms and submits a numbered pending changelist.
    /// </summary>
    public async Task<CommandResult> SubmitPendingChangeAsync(string changeId)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            await _notificationService.NotifyWarning("No changelist selected.", "Submit");
            return new CommandResult { Success = false, Message = "No changelist selected." };
        }

        if (IsDefaultChangeId(changeId))
        {
            const string message = "The default changelist cannot be submitted from B4U yet. Move files into a numbered changelist first.";
            await _notificationService.NotifyWarning(message, "Submit");
            return new CommandResult { Success = false, Message = message, TargetChangeId = changeId };
        }

        IReadOnlyList<OpenedFileRecord> openedFiles = await _perforceService.OpenedAsync(changeId);
        if (openedFiles.Count == 0)
        {
            string message = $"CL {changeId} has no opened files to submit.";
            await _notificationService.NotifyWarning(message, "Submit");
            return new CommandResult { Success = false, Message = message, TargetChangeId = changeId };
        }

        if (await _perforceService.HasUnresolved(changeId))
        {
            string message = $"CL {changeId} has unresolved files. Resolve them before submitting.";
            await _notificationService.NotifyWarning(message, "Submit");
            return new CommandResult { Success = false, Message = message, TargetChangeId = changeId };
        }

        if (await _perforceService.HasOutOfDate(changeId))
        {
            string message = $"CL {changeId} has out-of-date files. Sync or resolve before submitting.";
            await _notificationService.NotifyWarning(message, "Submit");
            return new CommandResult { Success = false, Message = message, TargetChangeId = changeId };
        }

        if (Splat.Locator.Current.GetService(typeof(IDialogService)) is not IDialogService dialogService)
        {
            const string message = "Dialog service is not available.";
            await _notificationService.NotifyError(message, "Submit");
            return new CommandResult { Success = false, Message = message, TargetChangeId = changeId };
        }

        PendingChangeViewModel? pendingChange = _pendingViewModel.PendingChanges.FirstOrDefault(change =>
            string.Equals(change.Change, changeId, StringComparison.OrdinalIgnoreCase));

        SubmitConfirmationDialogResult? confirmation = await dialogService.ShowSubmitConfirmationDialogAsync(
            new SubmitConfirmationRequest
            {
                ChangeId = changeId,
                Description = pendingChange?.Description ?? string.Empty,
                Workspace = pendingChange?.Workspace ?? _perforceService.Client ?? string.Empty,
                OpenedFileCount = openedFiles.Count
            });

        if (confirmation?.Confirmed != true)
        {
            return new CommandResult
            {
                Success = false,
                Message = "Submit cancelled.",
                TargetChangeId = changeId
            };
        }

        return await RunSubmitWithProgressAsync(changeId, openedFiles);
    }

    private Task<CommandResult> RunSubmitWithProgressAsync(
        string changeId,
        IReadOnlyList<OpenedFileRecord> openedFiles)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        _progressQueue.EnqueueProgressItem(changeId, async (queuedChangeId, progressViewModel) =>
        {
            try
            {
                progressViewModel.Start(
                    $"Submit CL {queuedChangeId}",
                    $"Preparing {openedFiles.Count} opened file(s) for submit...",
                    indeterminate: true);

                var accumulator = new SubmitProgressAccumulator();
                accumulator.SeedTotals(openedFiles.Count, $"Preparing {openedFiles.Count} opened file(s) for submit...");
                ApplySubmitProgress(progressViewModel, accumulator.GetSnapshot());

                long lastVersion = -1;
                SubmitPhase? lastPhase = null;

                using var samplingTimer = new System.Timers.Timer(100);
                samplingTimer.AutoReset = true;
                samplingTimer.Elapsed += (_, _) =>
                {
                    long currentVersion = accumulator.Version;
                    if (currentVersion == lastVersion)
                    {
                        return;
                    }

                    lastVersion = currentVersion;
                    SubmitProgress snapshot = accumulator.GetSnapshot();

                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        bool phaseChanged = snapshot.Phase != lastPhase;
                        lastPhase = snapshot.Phase;

                        ApplySubmitProgress(progressViewModel, snapshot);
                        if (phaseChanged)
                        {
                            _logger.Debug("Submit phase changed to {Phase}", snapshot.Phase);
                        }
                    });
                };

                SubmitResult submitResult;
                samplingTimer.Start();
                try
                {
                    submitResult = await _perforceService.SubmitWithAccumulatorAsync(
                        queuedChangeId,
                        accumulator,
                        progressViewModel.CancellationToken);
                }
                finally
                {
                    samplingTimer.Stop();
                }

                ApplySubmitProgress(progressViewModel, accumulator.GetSnapshot());

                await RefreshAfterSubmitAsync(queuedChangeId, openedFiles, submitResult.SubmittedChangeId);
                string submittedChangeId = string.IsNullOrWhiteSpace(submitResult.SubmittedChangeId)
                    ? queuedChangeId
                    : submitResult.SubmittedChangeId;

                await _notificationService.NotifySuccess(
                    $"Submitted CL {submittedChangeId}.",
                    "Submit");

                taskSource.TrySetResult(new CommandResult
                {
                    Success = true,
                    Message = submitResult.Message,
                    RawOutput = submitResult.RawOutput,
                    AffectedCount = openedFiles.Count,
                    SourceChangeId = queuedChangeId,
                    TargetChangeId = submittedChangeId,
                    Refresh = new RefreshPlan().AddBoth(queuedChangeId).AddPendingList(queuedChangeId)
                });
            }
            catch (OperationCanceledException)
            {
                _logger.Information("Submit operation cancelled for changelist {ChangeId}", queuedChangeId);
                await RefreshAfterFailedSubmitAsync(queuedChangeId);
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = "Submit cancelled.",
                    TargetChangeId = queuedChangeId
                });
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Submit operation failed for changelist {ChangeId}", queuedChangeId);
                await RefreshAfterFailedSubmitAsync(queuedChangeId);
                await _notificationService.NotifyError(ex, "Submit failed");
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = ex.Message,
                    Exception = ex,
                    TargetChangeId = queuedChangeId
                });
            }
            finally
            {
                progressViewModel.Stop();
            }
        },
        title: $"Submit CL {changeId}",
        details: $"{openedFiles.Count} opened file(s)");

        return taskSource.Task;
    }

    private async Task RefreshAfterSubmitAsync(
        string pendingChangeId,
        IReadOnlyList<OpenedFileRecord> openedFiles,
        string? submittedChangeId)
    {
        IReadOnlyList<string> depotFiles = openedFiles
            .Select(file => file.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        try
        {
            if (depotFiles.Count > 0)
            {
                await _navToolViewModel.RefreshFileStatusesAsync(depotFiles);
                _diffCoordinatorService.InvalidateDiffsForFiles(depotFiles);
            }

            await _pendingViewModel.RefreshPendingListPassiveAsync([pendingChangeId]);
            await ApplyRefreshPlanAsync(new RefreshPlan().AddBoth(pendingChangeId).AddPendingList(pendingChangeId));
        }
        catch (Exception ex)
        {
            _logger.Warning(
                ex,
                "Failed to refresh UI after submit of {PendingChangeId} to {SubmittedChangeId}",
                pendingChangeId,
                submittedChangeId);
        }
    }

    private async Task RefreshAfterFailedSubmitAsync(string changeId)
    {
        try
        {
            await _pendingViewModel.RefreshPendingListPassiveAsync([changeId]);
            await ApplyRefreshPlanAsync(new RefreshPlan().AddBoth(changeId).AddPendingList(changeId));
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh UI after failed submit of {ChangeId}", changeId);
        }
    }

    private static void ApplySubmitProgress(ProgressViewModel progressViewModel, SubmitProgress progress)
    {
        progressViewModel.Title = BuildSubmitProgressTitle(progress);
        progressViewModel.Details = BuildSubmitProgressDetails(progress);

        bool hasByteProgress = progress.BytesTotal > 0;
        bool hasFileProgress = progress.FilesTotal > 0;
        progressViewModel.Indeterminate = !hasByteProgress && !hasFileProgress;
        progressViewModel.Transferring = hasByteProgress || hasFileProgress;

        if (hasByteProgress)
        {
            long percent = (long)Math.Clamp(progress.BytesTransferred * 100.0 / progress.BytesTotal, 0, 100);
            progressViewModel.StandardProgress.Report(percent);
            return;
        }

        if (hasFileProgress)
        {
            long percent = (long)Math.Clamp(progress.FilesCompleted * 100.0 / progress.FilesTotal, 0, 100);
            progressViewModel.StandardProgress.Report(percent);
        }
    }

    private static string BuildSubmitProgressTitle(SubmitProgress progress)
    {
        if (progress.Phase == SubmitPhase.Completed)
        {
            return "Submit complete";
        }

        if (progress.Phase == SubmitPhase.Transferring && progress.FilesTotal > 0)
        {
            return $"Submitting files {progress.FilesCompleted} of {progress.FilesTotal}";
        }

        return progress.Phase switch
        {
            SubmitPhase.Transferring => "Transferring submit content",
            SubmitPhase.Committing => "Committing changelist",
            _ => "Preparing submit"
        };
    }

    private static string BuildSubmitProgressDetails(SubmitProgress progress)
    {
        string transferProgress = progress.CurrentFileBytesTotal > 0
            ? $"{FormatByteCount(progress.CurrentFileBytesTransferred)} / {FormatByteCount(progress.CurrentFileBytesTotal)}"
            : string.Empty;

        string? transferTarget = !string.IsNullOrWhiteSpace(progress.CurrentFile)
            ? progress.CurrentFile
            : progress.CurrentAction;

        if (!string.IsNullOrWhiteSpace(transferTarget) && !string.IsNullOrWhiteSpace(transferProgress))
        {
            return $"{transferTarget} ({transferProgress})";
        }

        if (!string.IsNullOrWhiteSpace(transferTarget))
        {
            return transferTarget;
        }

        return progress.Phase switch
        {
            SubmitPhase.Transferring => "Uploading file content to Perforce.",
            SubmitPhase.Committing => "Finalizing the changelist on the server.",
            SubmitPhase.Completed => string.Empty,
            _ => "Preparing changelist for submit."
        };
    }

    private static bool IsDefaultChangeId(string changeId) =>
        string.Equals(changeId, "default", StringComparison.OrdinalIgnoreCase)
        || string.Equals(changeId, "0", StringComparison.Ordinal);

    private static int CountNonEmptyLines(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return 0;
        }

        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
    }

    /// <summary>
    /// Show Get Revision dialog for advanced sync options.
    /// </summary>
    public async Task ShowGetRevisionDialogAsync(
        IReadOnlyList<string> paths,
        bool isFromHistory = false,
        string? historyChangeId = null)
    {
        var dialogService = Splat.Locator.Current.GetService(typeof(IDialogService)) as IDialogService;
        if (dialogService == null)
        {
            _logger.Error("DialogService not available");
            return;
        }

        var result = await dialogService.ShowGetRevisionDialogAsync(paths, isFromHistory, historyChangeId);

        if (result != null && result.Confirmed)
        {
            await SyncToRevisionAsync(result.Paths, result.Revision, result.Options);
        }
    }

    /// <summary>
    /// Shows the offline reconcile dialog for workspace-local paths and refreshes affected tools after apply.
    /// </summary>
    public async Task ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null)
    {
        if (localPaths.Count == 0)
        {
            await _notificationService.NotifyWarning("No local workspace paths found for reconcile.", "Reconcile");
            return;
        }

        var dialogService = Splat.Locator.Current.GetService(typeof(IDialogService)) as IDialogService;
        if (dialogService == null)
        {
            _logger.Error("DialogService not available");
            return;
        }

        ReconcileDialogResult? result = await dialogService.ShowReconcileDialogAsync(localPaths, preferredChangeId);
        if (result?.Confirmed != true || result.Request == null || result.Request.LocalPaths.Count == 0)
        {
            return;
        }

        try
        {
            CommandResult commandResult = await RunReconcileWithProgressAsync(result.Request);
            if (!commandResult.Success)
            {
                return;
            }

            IReadOnlyList<string> depotFiles = await GetDepotPathsAsync(result.Request.LocalPaths);
            if (depotFiles.Count > 0)
            {
                await _navToolViewModel.RefreshFileStatusesAsync(depotFiles);
            }

            await _pendingViewModel.Initialize();
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh UI after reconcile");
        }
    }

    /// <summary>
    /// Shows the submitted changelist undo dialog and opens undo results into the selected pending changelist.
    /// </summary>
    public async Task ShowChangeUndoDialogAsync(ChangeRecord sourceChange)
    {
        if (sourceChange == null || string.IsNullOrWhiteSpace(sourceChange.Change))
        {
            await _notificationService.NotifyWarning("No submitted changelist selected.", "Undo Changes");
            return;
        }

        var dialogService = Splat.Locator.Current.GetService(typeof(IDialogService)) as IDialogService;
        if (dialogService == null)
        {
            _logger.Error("DialogService not available");
            return;
        }

        ChangeUndoDialogResult? result = await dialogService.ShowChangeUndoDialogAsync(
            sourceChange,
            GetSelectedPendingChangeId());
        if (result?.Confirmed != true || result.Request == null)
        {
            return;
        }

        CommandResult commandResult = await RunChangeUndoWithProgressAsync(result.Request);
        if (!commandResult.Success)
        {
            return;
        }

        await ApplyRefreshPlanAsync(commandResult.Refresh);

        IReadOnlyList<string> depotFiles = result.Request.PreviewRecords.Count > 0
            ? result.Request.PreviewRecords
                .Select(static record => record.DepotFile)
                .Where(static path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
            : [];

        if (depotFiles.Count > 0)
        {
            await _navToolViewModel.RefreshFileStatusesAsync(depotFiles);
            _diffCoordinatorService.InvalidateDiffsForFiles(depotFiles);
        }
    }

    /// <summary>
    /// Shows the depot file revision undo dialog and opens undo results into the selected pending changelist.
    /// </summary>
    public async Task ShowFileUndoDialogAsync(FileHistoryRowViewModel sourceFile)
    {
        if (sourceFile == null || string.IsNullOrWhiteSpace(sourceFile.DepotFile) || sourceFile.Revision <= 0)
        {
            await _notificationService.NotifyWarning("No depot file revision selected.", "Undo Changes");
            return;
        }

        var dialogService = Splat.Locator.Current.GetService(typeof(IDialogService)) as IDialogService;
        if (dialogService == null)
        {
            _logger.Error("DialogService not available");
            return;
        }

        ChangeUndoDialogResult? result = await dialogService.ShowChangeUndoDialogAsync(
            sourceFile,
            GetSelectedPendingChangeId());
        if (result?.Confirmed != true || result.Request == null)
        {
            return;
        }

        CommandResult commandResult = await RunChangeUndoWithProgressAsync(result.Request);
        if (!commandResult.Success)
        {
            return;
        }

        await ApplyRefreshPlanAsync(commandResult.Refresh);
        await _navToolViewModel.RefreshFileStatusesAsync([sourceFile.DepotFile]);
        _diffCoordinatorService.InvalidateDiffsForFiles([sourceFile.DepotFile]);
    }

    private Task<CommandResult> RunChangeUndoWithProgressAsync(ChangeUndoRequest request)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        _progressQueue.EnqueueProgressItem(request, async (queuedRequest, progressViewModel) =>
        {
            string sourceChangeId = queuedRequest.SourceKind == ChangeUndoSourceKind.DepotFile
                ? queuedRequest.SourceSpec
                : queuedRequest.SourceChange.Change;
            string targetChangeId = string.IsNullOrWhiteSpace(queuedRequest.TargetChangeId)
                ? "default"
                : queuedRequest.TargetChangeId;

            try
            {
                progressViewModel.Start(
                    BuildQueuedUndoTitle(queuedRequest),
                    BuildQueuedUndoSummary(queuedRequest),
                    indeterminate: true);

                UndoResult undoResult = queuedRequest.SourceKind == ChangeUndoSourceKind.DepotFile
                    ? await _perforceService.UndoFileAsync(
                        queuedRequest.SourceSpec,
                        queuedRequest.TargetChangeId,
                        progressViewModel.CancellationToken)
                    : await _perforceService.UndoChangeAsync(
                        queuedRequest.SourceChange.Change,
                        queuedRequest.TargetChangeId,
                        progressViewModel.CancellationToken);

                foreach (PerforceIssue issue in undoResult.Issues)
                {
                    if (issue.Severity == PerforceIssueSeverity.Warning)
                    {
                        await _notificationService.NotifyWarning(issue.Message, "Undo Changes");
                    }
                    else if (issue.Severity == PerforceIssueSeverity.Error)
                    {
                        await _notificationService.NotifyError(issue.Message, "Undo Changes");
                    }
                }

                if (!undoResult.Success)
                {
                    taskSource.TrySetResult(new CommandResult
                    {
                        Success = false,
                        Message = undoResult.Issues.FirstOrDefault()?.Message ?? "Undo failed.",
                        RawOutput = undoResult.RawOutput,
                        SourceChangeId = sourceChangeId,
                        TargetChangeId = targetChangeId
                    });
                    return;
                }

                int affectedCount = undoResult.AffectedCount > 0
                    ? undoResult.AffectedCount
                    : queuedRequest.PreviewCount;

                await _notificationService.NotifySuccess(
                    $"Undo changes saved to CL {targetChangeId}.",
                    "Undo Changes");

                taskSource.TrySetResult(new CommandResult
                {
                    Success = true,
                    Message = $"Undo changes saved to CL {targetChangeId}.",
                    RawOutput = undoResult.RawOutput,
                    AffectedCount = affectedCount,
                    SourceChangeId = sourceChangeId,
                    TargetChangeId = targetChangeId,
                    Refresh = new RefreshPlan().AddOpened(targetChangeId).AddPendingList(targetChangeId)
                });
            }
            catch (OperationCanceledException)
            {
                _logger.Information("Undo operation cancelled for source {UndoSource}", sourceChangeId);
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = "Undo cancelled.",
                    SourceChangeId = sourceChangeId,
                    TargetChangeId = targetChangeId
                });
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Undo operation failed for source {UndoSource}", sourceChangeId);
                await _notificationService.NotifyError(ex, "Undo failed");
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = ex.Message,
                    Exception = ex,
                    SourceChangeId = sourceChangeId,
                    TargetChangeId = targetChangeId
                });
            }
            finally
            {
                progressViewModel.Stop();
            }
        },
        title: BuildQueuedUndoTitle(request),
        details: BuildQueuedUndoSummary(request));

        return taskSource.Task;
    }

    private static string BuildQueuedUndoTitle(ChangeUndoRequest request)
    {
        if (request.SourceKind == ChangeUndoSourceKind.DepotFile)
        {
            return string.IsNullOrWhiteSpace(request.SourceDepotFile)
                ? "Undo file"
                : $"Undo {Path.GetFileName(request.SourceDepotFile)}";
        }

        return $"Undo CL {request.SourceChange.Change}";
    }

    private static string BuildQueuedUndoSummary(ChangeUndoRequest request)
    {
        string targetChangeId = string.IsNullOrWhiteSpace(request.TargetChangeId)
            ? "default"
            : request.TargetChangeId;

        if (request.PreviewCount > 0)
        {
            return $"Opening {request.PreviewCount} undo file(s) into CL {targetChangeId}.";
        }

        if (request.SourceKind == ChangeUndoSourceKind.DepotFile)
        {
            return $"Opening undo results for {request.SourceSpec} into CL {targetChangeId}.";
        }

        if (request.SourceFileCount > 0)
        {
            return $"Opening undo results from {request.SourceFileCount} submitted file(s) into CL {targetChangeId}.";
        }

        return $"Opening undo results into CL {targetChangeId}.";
    }

    private Task<CommandResult> RunReconcileWithProgressAsync(ReconcileRequest request)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        _progressQueue.EnqueueProgressItem(request, async (queuedRequest, progressViewModel) =>
        {
            try
            {
                progressViewModel.Start("Reconcile offline work", "Preparing reconcile operation...", indeterminate: true);

                var accumulator = new ReconcilePreviewProgressAccumulator();
                ApplyReconcileProgress(progressViewModel, accumulator.GetSnapshot(), queuedRequest.SelectedCount);

                long lastVersion = -1;
                ReconcilePreviewPhase? lastPhase = null;

                using var samplingTimer = new System.Timers.Timer(100);
                samplingTimer.AutoReset = true;
                samplingTimer.Elapsed += (_, _) =>
                {
                    long currentVersion = accumulator.Version;
                    if (currentVersion == lastVersion)
                    {
                        return;
                    }

                    lastVersion = currentVersion;
                    ReconcilePreviewProgress snapshot = accumulator.GetSnapshot();

                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        bool phaseChanged = snapshot.Phase != lastPhase;
                        lastPhase = snapshot.Phase;

                        ApplyReconcileProgress(progressViewModel, snapshot, queuedRequest.SelectedCount);

                        if (phaseChanged)
                        {
                            _logger.Debug("Reconcile phase changed to {Phase}", snapshot.Phase);
                        }
                    });
                };

                samplingTimer.Start();
                try
                {
                    await _perforceService.ReconcileWithAccumulatorAsync(
                        queuedRequest.LocalPaths,
                        accumulator,
                        queuedRequest.IncludeEdits,
                        queuedRequest.IncludeAdds,
                        queuedRequest.IncludeDeletes,
                        useIgnoreFile: queuedRequest.UseIgnoreRules,
                        detectMoves: queuedRequest.DetectMoves,
                        minimizeDigest: true,
                        changeId: queuedRequest.ChangeId,
                        parallelism: 4,
                        cancellationToken: progressViewModel.CancellationToken);
                }
                finally
                {
                    samplingTimer.Stop();
                }

                ApplyReconcileProgress(progressViewModel, accumulator.GetSnapshot(), queuedRequest.SelectedCount);

                await _notificationService.NotifySuccess(
                    $"Reconciled {queuedRequest.SelectedCount} item(s).",
                    "Reconcile");

                taskSource.TrySetResult(new CommandResult
                {
                    Success = true,
                    Message = $"Reconciled {queuedRequest.SelectedCount} item(s)",
                    AffectedCount = queuedRequest.SelectedCount
                });
            }
            catch (OperationCanceledException)
            {
                _logger.Information("Reconcile operation cancelled by user");
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = "Reconcile cancelled"
                });
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Reconcile operation failed");
                await _notificationService.NotifyError(ex, "Reconcile failed");
                taskSource.TrySetResult(new CommandResult
                {
                    Success = false,
                    Message = ex.Message,
                    Exception = ex
                });
            }
            finally
            {
                progressViewModel.Stop();
            }
        },
        title: "Reconcile offline work",
        details: BuildQueuedReconcileSummary(request));

        return taskSource.Task;
    }

    private static string BuildQueuedReconcileSummary(ReconcileRequest request)
    {
        if (request.LocalPaths.Count == 0)
        {
            return "No reconcile targets queued";
        }

        return request.LocalPaths.Count == 1
            ? request.LocalPaths[0]
            : $"{request.LocalPaths.Count} paths queued";
    }

    private static void ApplyReconcileProgress(
        ProgressViewModel progressViewModel,
        ReconcilePreviewProgress progress,
        int selectedCount)
    {
        progressViewModel.Title = BuildReconcileProgressTitle(progress, selectedCount);
        progressViewModel.Details = BuildReconcileProgressDetails(progress);

        if (progress.ItemsTotal > 0)
        {
            progressViewModel.Indeterminate = false;
            progressViewModel.Transferring = true;
            long percent = (long)Math.Clamp(progress.ItemsCompleted * 100.0 / progress.ItemsTotal, 0, 100);
            progressViewModel.StandardProgress.Report(percent);
            return;
        }

        progressViewModel.Indeterminate = true;
        progressViewModel.Transferring = false;
    }

    private static string BuildReconcileProgressTitle(ReconcilePreviewProgress progress, int selectedCount)
    {
        if (progress.Phase == ReconcilePreviewPhase.Completed)
        {
            return "Reconcile complete";
        }

        if (progress.ItemsTotal > 0)
        {
            return progress.Phase == ReconcilePreviewPhase.Matching
                ? $"Matching files {progress.ItemsCompleted} of {progress.ItemsTotal}"
                : $"Reconciling files {progress.ItemsCompleted} of {progress.ItemsTotal}";
        }

        return progress.Phase switch
        {
            ReconcilePreviewPhase.Matching => "Matching moved files",
            ReconcilePreviewPhase.Reconciling when selectedCount > 0 => $"Reconciling {selectedCount} selected item(s)",
            ReconcilePreviewPhase.Reconciling => "Applying reconcile changes",
            _ => "Scanning reconcile targets"
        };
    }

    private static string BuildReconcileProgressDetails(ReconcilePreviewProgress progress)
    {
        string description = progress.Description?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(description)
            && !string.Equals(description, "Applying reconcile changes...", StringComparison.Ordinal))
        {
            return description;
        }

        return progress.Phase switch
        {
            ReconcilePreviewPhase.Matching => "Comparing add and delete candidates for move pairing.",
            ReconcilePreviewPhase.Completed => string.Empty,
            _ => "Opening selected offline changes into the target changelist."
        };
    }

    /// <summary>
    /// Refresh UI components after sync operation.
    /// </summary>
    private async Task RefreshAfterSyncAsync(IReadOnlyList<Perforce.Records.SyncRecord> results)
    {
        if (results.Count == 0)
        {
            return;
        }

        try
        {
            var depotFiles = results.Select(r => r.DepotFile).ToList();

            // Update Nav tree file statuses
            await _navToolViewModel.RefreshFileStatusesAsync(depotFiles);

            // Update Pending view opened files if any synced files are opened
            await _pendingViewModel.Initialize();

            // Clear any stale diff views for synced files
            _diffCoordinatorService.InvalidateDiffsForFiles(depotFiles);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing UI after sync");
        }
    }

    #endregion
}
