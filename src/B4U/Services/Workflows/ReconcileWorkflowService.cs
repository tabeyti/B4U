using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using Serilog;

namespace B4U.Services.Workflows;

/// <summary>
/// Handles reconcile workflow orchestration.
/// </summary>
public class ReconcileWorkflowService : IReconcileWorkflowService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly PendingViewModel _pendingViewModel;
    private readonly ProgressQueueViewModel _progressQueue;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReconcileWorkflowService"/> class.
    /// </summary>
    public ReconcileWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        NavToolViewModel navToolViewModel,
        PendingViewModel pendingViewModel,
        ProgressQueueViewModel progressQueue,
        INotificationService notificationService,
        IDialogService dialogService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _navToolViewModel = navToolViewModel;
        _pendingViewModel = pendingViewModel;
        _progressQueue = progressQueue;
        _notificationService = notificationService;
        _dialogService = dialogService;
    }

    /// <inheritdoc />
    public async Task ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null)
    {
        if (localPaths.Count == 0)
        {
            await _notificationService.NotifyWarning("No local workspace paths found for reconcile.", "Reconcile");
            return;
        }

        ReconcileDialogResult? result = await _dialogService.ShowReconcileDialogAsync(localPaths, preferredChangeId);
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

    private Task<CommandResult> RunReconcileWithProgressAsync(ReconcileRequest request)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        string commandGroupId = $"{Guid.NewGuid():N}/reconcile-offline-work";

        _progressQueue.EnqueueProgressItem(request, async (queuedRequest, progressViewModel) =>
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup("Reconcile Offline Work", commandGroupId);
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
        WorkflowProgressPresenter.ApplyReconcileProgress(progressViewModel, progress, selectedCount);
    }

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
