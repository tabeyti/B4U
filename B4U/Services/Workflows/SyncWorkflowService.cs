using B4U.Converters;
using B4U.Models;
using B4U.Models.Notifications;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Services.Workflows;

/// <summary>
/// Handles sync and workspace mutation workflows.
/// </summary>
public class SyncWorkflowService : ISyncWorkflowService
{
    private static readonly TimeSpan SyncPreviewTimeout = TimeSpan.FromMinutes(2);

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly PendingViewModel _pendingViewModel;
    private readonly ProgressQueueViewModel _progressQueue;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly IRefreshCoordinator _refreshCoordinator;

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncWorkflowService"/> class.
    /// </summary>
    public SyncWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        NavToolViewModel navToolViewModel,
        PendingViewModel pendingViewModel,
        ProgressQueueViewModel progressQueue,
        INotificationService notificationService,
        IDialogService dialogService,
        IDiffCoordinatorService diffCoordinatorService,
        IRefreshCoordinator refreshCoordinator)
    {
        _logger = logger;
        _perforceService = perforceService;
        _navToolViewModel = navToolViewModel;
        _pendingViewModel = pendingViewModel;
        _progressQueue = progressQueue;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _diffCoordinatorService = diffCoordinatorService;
        _refreshCoordinator = refreshCoordinator;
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
            alreadyCurrentMessage: "Get Latest completed",
            previewBeforeSync: false);
    }

    /// <inheritdoc />
    public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) =>
        SyncToRevisionAsync(
            depotPaths,
            revision: "#0",
            options: null);

    /// <inheritdoc />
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
            using IDisposable commandGroup = _perforceService.BeginCommandGroup("Mark Files For Add");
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

    /// <inheritdoc />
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
            using IDisposable commandGroup = _perforceService.BeginCommandGroup("Mark Files For Delete");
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
        string alreadyCurrentMessage,
        bool previewBeforeSync = true)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        string commandGroupId = BuildSyncCommandGroupId(progressTitle);

        _progressQueue.EnqueueProgressItem(paths.ToList(), async (queuedPaths, progressViewModel) =>
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup(progressTitle, commandGroupId);
            try
            {
                progressViewModel.Start("Building sync plan", BuildSyncPlanDetails(queuedPaths), indeterminate: true);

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

                SyncPreviewSummary? previewSummary = null;
                IReadOnlyList<SyncRecord> results;
                try
                {
                    if (previewBeforeSync)
                    {
                        using var previewTimeoutSource = CancellationTokenSource.CreateLinkedTokenSource(progressViewModel.CancellationToken);
                        previewTimeoutSource.CancelAfter(SyncPreviewTimeout);

                        try
                        {
                            previewSummary = await _perforceService.GetSyncPreviewSummaryWithAccumulatorAsync(
                                queuedPaths,
                                revision,
                                executionOptions,
                                accumulator,
                                previewTimeoutSource.Token);
                        }
                        catch (OperationCanceledException) when (!progressViewModel.CancellationToken.IsCancellationRequested
                            && previewTimeoutSource.IsCancellationRequested)
                        {
                            _logger.Warning(
                                "Sync preview did not complete within {TimeoutSeconds} seconds; continuing sync without preview totals",
                                SyncPreviewTimeout.TotalSeconds);

                            accumulator.Update(
                                SyncPhase.Scanning,
                                filesTotal: 0,
                                filesCompleted: 0,
                                bytesTotal: 0,
                                bytesTransferred: 0,
                                currentFileBytesTransferred: 0,
                                currentFileBytesTotal: 0,
                                currentFile: null,
                                currentAction: "Sync plan timed out; starting file sync.",
                                deletesCompleted: 0);
                        }

                        if (previewSummary is not null)
                        {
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

                            accumulator.SeedTotals(
                                previewSummary.TotalFiles,
                                previewSummary.TotalTransferBytes,
                                BuildSyncPlanReadyDetails(previewSummary));

                            WorkflowProgressPresenter.ApplySyncProgress(progressViewModel, accumulator.GetSnapshot());
                        }
                    }

                    if (!previewBeforeSync)
                    {
                        progressViewModel.Start("Syncing opened files", BuildQueuedPathSummary(queuedPaths), indeterminate: true);
                    }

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
                    if (!previewBeforeSync)
                    {
                        await RefreshSyncedPathsAsync(queuedPaths);
                    }

                    if (previewBeforeSync)
                    {
                        await _notificationService.NotifyInfo(alreadyCurrentMessage);
                    }
                    else
                    {
                        await _notificationService.NotifySuccess(alreadyCurrentMessage);
                    }

                    taskSource.TrySetResult(new CommandResult { Success = true, Message = alreadyCurrentMessage });
                    return;
                }

                await RefreshAfterSyncAsync(results);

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

    private async Task RefreshAfterSyncAsync(IReadOnlyList<SyncRecord> results)
    {
        if (results.Count == 0)
        {
            return;
        }

        try
        {
            List<string> depotFiles = results.Select(r => r.DepotFile).ToList();
            await _navToolViewModel.RefreshFileStatusesAsync(depotFiles);
            await _pendingViewModel.Initialize();
            _diffCoordinatorService.InvalidateDiffsForFiles(depotFiles);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing UI after sync");
        }
    }

    private async Task RefreshSyncedPathsAsync(IReadOnlyList<string> depotFiles)
    {
        if (depotFiles.Count == 0)
        {
            return;
        }

        try
        {
            await _navToolViewModel.RefreshFileStatusesAsync(depotFiles);
            await _pendingViewModel.Initialize();
            _diffCoordinatorService.InvalidateDiffsForFiles(depotFiles);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing UI after opened-file sync");
        }
    }

    private static string BuildQueuedPathSummary(IReadOnlyList<string> paths) =>
        WorkflowProgressPresenter.BuildQueuedPathSummary(paths);

    private static string BuildSyncPlanDetails(IReadOnlyList<string> paths)
    {
        string pathSummary = WorkflowProgressPresenter.BuildQueuedPathSummary(paths);
        return $"Previewing {pathSummary} before file transfer starts.";
    }

    private static string BuildSyncPlanReadyDetails(SyncPreviewSummary previewSummary)
    {
        if (previewSummary.DeleteFiles > 0 && previewSummary.TransferFiles > 0)
        {
            return $"Plan ready: {previewSummary.DeleteFiles} remove, {previewSummary.TransferFiles} copy.";
        }

        if (previewSummary.DeleteFiles > 0)
        {
            return $"Plan ready: {previewSummary.DeleteFiles} file(s) to remove.";
        }

        if (previewSummary.TransferFiles > 0)
        {
            return $"Plan ready: {previewSummary.TransferFiles} file(s) to copy.";
        }

        return $"Plan ready: {previewSummary.TotalFiles} file(s).";
    }

    private static int CountNonEmptyLines(string? output) =>
        WorkflowProgressPresenter.CountNonEmptyLines(output);

    private async Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths)
    {
        if (localPaths.Count == 0)
        {
            return [];
        }

        IReadOnlyList<WhereRecord> whereRecords = await _perforceService.WhereAsync(localPaths);
        return whereRecords
            .Where(r => !r.Unmap && !string.IsNullOrWhiteSpace(r.DepotFile))
            .Select(r => r.DepotFile)
            .ToList();
    }
}
