using B4U.Converters;
using B4U.Models;
using B4U.Models.Notifications;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Services.Workflows;

/// <summary>
/// Handles sync workflows.
/// </summary>
public class SyncWorkflowService : ISyncWorkflowService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly ProgressQueueViewModel _progressQueue;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly AppState _appState;

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncWorkflowService"/> class.
    /// </summary>
    public SyncWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        ProgressQueueViewModel progressQueue,
        INotificationService notificationService,
        IDialogService dialogService,
        IDiffCoordinatorService diffCoordinatorService,
        IRefreshCoordinator refreshCoordinator,
        AppState appState)
    {
        _logger = logger;
        _perforceService = perforceService;
        _progressQueue = progressQueue;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _diffCoordinatorService = diffCoordinatorService;
        _refreshCoordinator = refreshCoordinator;
        _appState = appState;
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
    public async Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No paths specified" };
        }

        _logger.Information("Syncing {Count} opened file(s) to head", paths.Count);
        return await RunSyncWithProgressAsync(
            paths,
            revision: "#head",
            options: null,
            progressTitle: "Get Latest",
            alreadyCurrentMessage: "Get Latest completed");
    }

    /// <inheritdoc />
    public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) =>
        SyncToRevisionAsync(
            depotPaths,
            revision: "#0",
            options: null);

    /// <inheritdoc />
    public async Task<CommandResult> SyncToRevisionAsync(
        IReadOnlyList<string> paths,
        string? revision = null,
        SyncOptions? options = null)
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

    /// <inheritdoc />
    public async Task ShowGetRevisionDialogAsync(
        IReadOnlyList<string> paths,
        bool isFromHistory = false,
        string? historyChangeId = null)
    {
        GetRevisionDialogResult? result = await _dialogService.ShowGetRevisionDialogAsync(paths, isFromHistory, historyChangeId);

        if (result != null && result.Confirmed)
        {
            await SyncToRevisionAsync(result.Paths, result.Revision, result.Options);
        }
    }

    private Task<CommandResult> RunSyncWithProgressAsync(
        IReadOnlyList<string> paths,
        string? revision,
        SyncOptions? options,
        string progressTitle,
        string alreadyCurrentMessage)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        string commandGroupId = BuildSyncCommandGroupId(progressTitle);

        _progressQueue.EnqueueProgressItem(paths.ToList(), async (queuedPaths, progressViewModel) =>
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup(progressTitle, commandGroupId);
            try
            {
                progressViewModel.Start("Starting sync", BuildSyncStartDetails(queuedPaths), indeterminate: true);

                SyncOptions executionOptions = options is null
                    ? new SyncOptions()
                    : new SyncOptions
                    {
                        Force = options.Force,
                        SafeUpdate = options.SafeUpdate,
                        ChangelistFilter = options.ChangelistFilter,
                        Preview = false
                    };

                var accumulator = new SyncProgressAccumulator();
                long lastVersion = -1;
                SyncPhase? lastPhase = null;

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
                    SyncProgress snapshot = accumulator.GetSnapshot();

                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        bool phaseChanged = snapshot.Phase != lastPhase;
                        lastPhase = snapshot.Phase;

                        WorkflowProgressPresenter.ApplySyncProgress(progressViewModel, snapshot);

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
                var startTime = DateTime.Now;

                IReadOnlyList<SyncRecord> results;
                try
                {
                    results = await _perforceService
                        .SyncWithAccumulatorAsync(
                            queuedPaths,
                            revision,
                            executionOptions,
                            accumulator,
                            progressViewModel.CancellationToken);
                }
                finally
                {
                    samplingTimer.Stop();
                }

                var finalSnapshot = accumulator.GetSnapshot();
                WorkflowProgressPresenter.ApplySyncProgress(progressViewModel, finalSnapshot);
                _logger.Debug(
                    "Sync finished with final snapshot {Phase} - {Completed}/{Total} bytes {BytesTransferred}/{BytesTotal}",
                    finalSnapshot.Phase,
                    finalSnapshot.FilesCompleted,
                    finalSnapshot.FilesTotal,
                    finalSnapshot.BytesTransferred,
                    finalSnapshot.BytesTotal);

                if (results.Count == 0)
                {
                    await RefreshSyncStateAsync(queuedPaths);
                    await RecordLastSyncAsync(queuedPaths, revision);
                    await _notificationService.NotifyInfo(alreadyCurrentMessage);
                    taskSource.TrySetResult(new CommandResult { Success = true, Message = alreadyCurrentMessage });
                    return;
                }

                await RefreshSyncStateAsync(results.Select(r => r.DepotFile).ToList());
                await RecordLastSyncAsync(queuedPaths, revision);

                await _notificationService.NotifyAsync(new AppNotificationRequest
                {
                    Title = "Sync Complete",
                    Message = $"Synced {results.Count} file(s) in {TimeAgoDateConverter.GetTimeSinceString(startTime)}",
                    Severity = AppNotificationSeverity.Success,
                    Category = AppNotificationCategory.SyncCompleted,
                    AllowNativeNotification = true,
                    Action = new AppNotificationAction
                    {
                        Kind = AppNotificationActionKind.OpenB4U
                    }
                });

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

    private static string BuildSyncCommandGroupId(string progressTitle)
    {
        string slug = progressTitle.Replace(' ', '-').ToLowerInvariant();
        return $"{Guid.NewGuid():N}/{slug}";
    }

    private async Task RefreshSyncStateAsync(IReadOnlyList<string> depotFiles)
    {
        if (depotFiles.Count == 0)
        {
            return;
        }

        try
        {
            await _refreshCoordinator.ApplyRefreshPlanAsync(new RefreshPlan().AddNavDepotFiles(depotFiles));
            await _refreshCoordinator.RefreshVisibleToolsAsync();
            _diffCoordinatorService.InvalidateDiffsForFiles(depotFiles);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing UI after sync");
        }
    }

    private async Task RecordLastSyncAsync(IReadOnlyList<string> paths, string? revision)
    {
        string? changeId = LastSyncInfo.FindRequestedChangeId(paths, revision);
        if (changeId is null)
        {
            try
            {
                ChangeRecord? latestHaveChange = await _perforceService.GetLatestHaveChangeAsync(paths);
                changeId = latestHaveChange?.Change;
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to resolve the changelist for last sync information");
            }
        }

        LastSyncInfo lastSyncInfo = LastSyncInfo.Create(
            changeId,
            paths,
            revision,
            DateTimeOffset.Now);
        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => _appState.LastSyncInfo = lastSyncInfo);
    }

    private static string BuildQueuedPathSummary(IReadOnlyList<string> paths) =>
        WorkflowProgressPresenter.BuildQueuedPathSummary(paths);

    private static string BuildSyncStartDetails(IReadOnlyList<string> paths)
    {
        string pathSummary = WorkflowProgressPresenter.BuildQueuedPathSummary(paths);
        return $"Syncing {pathSummary}";
    }

    private static int CountNonEmptyLines(string? output) =>
        WorkflowProgressPresenter.CountNonEmptyLines(output);

}
