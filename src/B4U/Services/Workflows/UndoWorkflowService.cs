using System;
using System.Collections.Generic;
using System.IO;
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
/// Handles undo workflow orchestration.
/// </summary>
public class UndoWorkflowService : IUndoWorkflowService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly ProgressQueueViewModel _progressQueue;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly PendingViewModel _pendingViewModel;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IPendingFileWorkflowService _pendingFileWorkflowService;

    /// <summary>
    /// Initializes a new instance of the <see cref="UndoWorkflowService"/> class.
    /// </summary>
    public UndoWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        ProgressQueueViewModel progressQueue,
        NavToolViewModel navToolViewModel,
        PendingViewModel pendingViewModel,
        IDiffCoordinatorService diffCoordinatorService,
        INotificationService notificationService,
        IDialogService dialogService,
        IRefreshCoordinator refreshCoordinator,
        IPendingFileWorkflowService pendingFileWorkflowService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _progressQueue = progressQueue;
        _navToolViewModel = navToolViewModel;
        _pendingViewModel = pendingViewModel;
        _diffCoordinatorService = diffCoordinatorService;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _refreshCoordinator = refreshCoordinator;
        _pendingFileWorkflowService = pendingFileWorkflowService;
    }

    /// <inheritdoc />
    public async Task ShowChangeUndoDialogAsync(ChangeRecord sourceChange)
    {
        if (sourceChange == null || string.IsNullOrWhiteSpace(sourceChange.Change))
        {
            await _notificationService.NotifyWarning("No submitted changelist selected.", "Undo Changes");
            return;
        }

        ChangeUndoDialogResult? result = await _dialogService.ShowChangeUndoDialogAsync(
            sourceChange,
            _pendingFileWorkflowService.GetSelectedPendingChangeId());
        if (result?.Confirmed != true || result.Request == null)
        {
            return;
        }

        CommandResult commandResult = await RunChangeUndoWithProgressAsync(result.Request);
        if (!commandResult.Success)
        {
            return;
        }

        await _refreshCoordinator.ApplyRefreshPlanAsync(commandResult.Refresh);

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

    /// <inheritdoc />
    public async Task ShowFileUndoDialogAsync(FileHistoryRowViewModel sourceFile)
    {
        if (sourceFile == null || string.IsNullOrWhiteSpace(sourceFile.DepotFile) || sourceFile.Revision <= 0)
        {
            await _notificationService.NotifyWarning("No depot file revision selected.", "Undo Changes");
            return;
        }

        ChangeUndoDialogResult? result = await _dialogService.ShowChangeUndoDialogAsync(
            sourceFile,
            _pendingFileWorkflowService.GetSelectedPendingChangeId());
        if (result?.Confirmed != true || result.Request == null)
        {
            return;
        }

        CommandResult commandResult = await RunChangeUndoWithProgressAsync(result.Request);
        if (!commandResult.Success)
        {
            return;
        }

        await _refreshCoordinator.ApplyRefreshPlanAsync(commandResult.Refresh);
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
}
