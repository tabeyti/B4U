using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using B4U.Extensions;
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
/// Handles submit workflows for pending changelists.
/// </summary>
public class SubmitWorkflowService : ISubmitWorkflowService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly PendingViewModel _pendingViewModel;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly ProgressQueueViewModel _progressQueue;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IExternalToolService _externalToolService;
    private readonly IPathResolutionService _pathResolutionService;
    private readonly SemaphoreSlim _conditionalSubmitGate = new(1, 1);

    /// <summary>
    /// Initializes a new instance of the <see cref="SubmitWorkflowService"/> class.
    /// </summary>
    public SubmitWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        PendingViewModel pendingViewModel,
        NavToolViewModel navToolViewModel,
        IDiffCoordinatorService diffCoordinatorService,
        INotificationService notificationService,
        IDialogService dialogService,
        ProgressQueueViewModel progressQueue,
        IRefreshCoordinator refreshCoordinator,
        IExternalToolService externalToolService,
        IPathResolutionService pathResolutionService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _pendingViewModel = pendingViewModel;
        _navToolViewModel = navToolViewModel;
        _diffCoordinatorService = diffCoordinatorService;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _progressQueue = progressQueue;
        _refreshCoordinator = refreshCoordinator;
        _externalToolService = externalToolService;
        _pathResolutionService = pathResolutionService;
    }

    /// <inheritdoc />
    public async Task<CommandResult> SubmitPendingChangeAsync(string changeId)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            await _notificationService.NotifyWarning("No changelist selected.", "Submit");
            return new CommandResult { Success = false, Message = "No changelist selected." };
        }

        if (WorkflowProgressPresenter.IsDefaultChangeId(changeId))
        {
            const string message = "The default changelist cannot be submitted from B4U yet. Move files into a numbered changelist first.";
            await _notificationService.NotifyWarning(message, "Submit");
            return new CommandResult { Success = false, Message = message, TargetChangeId = changeId };
        }

        ExternalToolDefinition? submitOverrideTool = _externalToolService.GetSubmitOverrideTool();
        if (submitOverrideTool != null)
        {
            if (_externalToolService.SubmitOverrideBehavior == ExternalToolOverrideBehavior.RunThenContinueOnSuccess)
            {
                return await RunSubmitAfterOverrideAsync(changeId, submitOverrideTool);
            }

            return await RunSubmitOverrideAsync(changeId, submitOverrideTool);
        }

        return await RunNativeSubmitAsync(changeId);
    }

    private async Task<CommandResult> RunNativeSubmitAsync(string changeId)
    {
        string commandGroupId = BuildSubmitCommandGroupId(changeId);
        using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Submit CL {changeId}", commandGroupId);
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

        SubmitConfirmationDialogResult? confirmation = await _dialogService.ShowSubmitConfirmationDialogAsync(
            new SubmitConfirmationRequest
            {
                ChangeId = changeId,
                Description = _pendingViewModel.PendingChanges.FirstOrDefault(change =>
                    string.Equals(change.Change, changeId, StringComparison.OrdinalIgnoreCase))?.Description ?? string.Empty,
                Workspace = _pendingViewModel.PendingChanges.FirstOrDefault(change =>
                    string.Equals(change.Change, changeId, StringComparison.OrdinalIgnoreCase))?.Workspace ?? _perforceService.Client ?? string.Empty,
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

        return await RunSubmitWithProgressAsync(changeId, openedFiles, commandGroupId);
    }

    private async Task<CommandResult> RunSubmitOverrideAsync(string changeId, ExternalToolDefinition tool)
    {
        _logger.Information(
            "Using submit override tool '{ToolName}' for changelist {ChangeId}",
            tool.Name, changeId);

        IReadOnlyList<OpenedFileRecord> openedFiles = await TryGetSubmitOverrideOpenedFilesAsync(changeId);
        ExternalToolExecutionContext context = await BuildSubmitOverrideContextAsync(changeId, openedFiles);

        ExternalToolResult result = await _externalToolService.ExecuteSubmitOverrideAsync(changeId, context);

        if (result.Success)
        {
            await _notificationService.NotifySuccess(
                $"Submit override tool '{tool.Name}' completed successfully for CL {changeId}.",
                "Submit Override");

            // Refresh after external tool completes - the tool is responsible for the actual submit
            await RefreshAfterExternalSubmitAsync(changeId);

            return new CommandResult
            {
                Success = true,
                Message = $"Submit override tool '{tool.Name}' completed.",
                RawOutput = result.StandardOutput,
                TargetChangeId = changeId,
                Refresh = new RefreshPlan().AddBoth(changeId).AddPendingList(changeId)
            };
        }
        else
        {
            string errorMessage = !string.IsNullOrWhiteSpace(result.ErrorMessage)
                ? result.ErrorMessage
                : !string.IsNullOrWhiteSpace(result.StandardError)
                    ? result.StandardError
                    : $"Submit override tool exited with code {result.ExitCode}";

            await _notificationService.NotifyError(
                $"Submit override tool '{tool.Name}' failed: {errorMessage}",
                "Submit Override");

            return new CommandResult
            {
                Success = false,
                Message = errorMessage,
                RawOutput = result.StandardOutput,
                TargetChangeId = changeId
            };
        }
    }

    private async Task<CommandResult> RunSubmitAfterOverrideAsync(string changeId, ExternalToolDefinition tool)
    {
        if (!await _conditionalSubmitGate.WaitAsync(0))
        {
            const string message = "A submit override tool is already running. Wait for it to finish before submitting.";
            await _notificationService.NotifyWarning(message, "Submit Override");
            return new CommandResult { Success = false, Message = message, TargetChangeId = changeId };
        }

        try
        {
            string commandGroupId = BuildSubmitCommandGroupId(changeId);
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Submit CL {changeId}", commandGroupId);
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

            SubmitConfirmationDialogResult? confirmation = await _dialogService.ShowSubmitConfirmationDialogAsync(
                new SubmitConfirmationRequest
                {
                    ChangeId = changeId,
                    Description = _pendingViewModel.PendingChanges.FirstOrDefault(change =>
                        string.Equals(change.Change, changeId, StringComparison.OrdinalIgnoreCase))?.Description ?? string.Empty,
                    Workspace = _pendingViewModel.PendingChanges.FirstOrDefault(change =>
                        string.Equals(change.Change, changeId, StringComparison.OrdinalIgnoreCase))?.Workspace ?? _perforceService.Client ?? string.Empty,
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

            ExternalToolResult result = await ExecuteSubmitOverrideToolAsync(changeId, tool, openedFiles);
            if (!result.Success)
            {
                string errorMessage = BuildSubmitOverrideErrorMessage(result);
                await _notificationService.NotifyWarning(
                    $"Submit override tool '{tool.Name}' stopped submit: {errorMessage}",
                    "Submit Override");

                return new CommandResult
                {
                    Success = false,
                    Message = errorMessage,
                    RawOutput = result.StandardOutput,
                    TargetChangeId = changeId
                };
            }

            _logger.Information(
                "Submit override tool '{ToolName}' succeeded for changelist {ChangeId}; continuing with native submit",
                tool.Name, changeId);

            return await RunSubmitWithProgressAsync(changeId, openedFiles, commandGroupId);
        }
        finally
        {
            _conditionalSubmitGate.Release();
        }
    }

    private async Task<ExternalToolResult> ExecuteSubmitOverrideToolAsync(
        string changeId,
        ExternalToolDefinition tool,
        IReadOnlyList<OpenedFileRecord> openedFiles)
    {
        _logger.Information(
            "Using submit override tool '{ToolName}' for changelist {ChangeId}",
            tool.Name, changeId);

        ExternalToolExecutionContext context = await BuildSubmitOverrideContextAsync(changeId, openedFiles);
        return await _externalToolService.ExecuteSubmitOverrideAsync(changeId, context);
    }

    private async Task<ExternalToolExecutionContext> BuildSubmitOverrideContextAsync(
        string changeId,
        IReadOnlyList<OpenedFileRecord> openedFiles)
    {
        List<string> depotFiles = openedFiles
            .Select(file => file.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        IReadOnlyList<string> localFiles;
        try
        {
            localFiles = await _pathResolutionService.GetLocalPathsAsync(depotFiles);
        }
        catch (Exception ex)
        {
            _logger.Warning(
                ex,
                "Failed to map local files for submit override context for changelist {ChangeId}; running override without local file selections",
                changeId);
            localFiles = [];
        }

        return CreateSubmitOverrideContext(
            changeId,
            depotFiles,
            localFiles,
            _perforceService.User,
            _perforceService.Port,
            _perforceService.Client,
            _navToolViewModel.WorkspaceRoot);
    }

    internal static ExternalToolExecutionContext CreateSubmitOverrideContext(
        string changeId,
        IReadOnlyList<string> depotFiles,
        IReadOnlyList<string> localFiles,
        string? user,
        string? port,
        string? client,
        string? localDirectory)
    {
        return new ExternalToolExecutionContext
        {
            ChangelistNumber = changeId,
            DepotFiles = depotFiles
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            LocalFiles = localFiles
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            User = user,
            Port = port,
            Client = client,
            LocalDirectory = localDirectory
        };
    }

    private async Task<IReadOnlyList<OpenedFileRecord>> TryGetSubmitOverrideOpenedFilesAsync(string changeId)
    {
        try
        {
            return await _perforceService.OpenedAsync(changeId);
        }
        catch (Exception ex)
        {
            _logger.Warning(
                ex,
                "Failed to collect opened files for submit override context for changelist {ChangeId}; running override without file selections",
                changeId);
            return [];
        }
    }

    private static string BuildSubmitOverrideErrorMessage(ExternalToolResult result) =>
        !string.IsNullOrWhiteSpace(result.ErrorMessage)
            ? result.ErrorMessage
            : !string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardError
                : $"Submit override tool exited with code {result.ExitCode}";

    private async Task RefreshAfterExternalSubmitAsync(string changeId)
    {
        try
        {
            await _pendingViewModel.RefreshPendingListPassiveAsync([changeId]);
            await _refreshCoordinator.ApplyRefreshPlanAsync(
                new RefreshPlan().AddBoth(changeId).AddPendingList(changeId));
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh UI after external submit override for {ChangeId}", changeId);
        }
    }

    private Task<CommandResult> RunSubmitWithProgressAsync(
        string changeId,
        IReadOnlyList<OpenedFileRecord> openedFiles,
        string commandGroupId)
    {
        var taskSource = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        _progressQueue.EnqueueProgressItem(changeId, async (queuedChangeId, progressViewModel) =>
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Submit CL {queuedChangeId}", commandGroupId);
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

    private static string BuildSubmitCommandGroupId(string changeId) =>
        $"{Guid.NewGuid():N}/submit-cl-{changeId}";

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
                await _navToolViewModel.RefreshWorkspaceFileStatusesAsync(depotFiles);
                _diffCoordinatorService.InvalidateDiffsForFiles(depotFiles);
            }

            await _pendingViewModel.RefreshPendingListPassiveAsync([pendingChangeId]);
            await _refreshCoordinator.ApplyRefreshPlanAsync(new RefreshPlan().AddBoth(pendingChangeId).AddPendingList(pendingChangeId));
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
            await _refreshCoordinator.ApplyRefreshPlanAsync(new RefreshPlan().AddBoth(changeId).AddPendingList(changeId));
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh UI after failed submit of {ChangeId}", changeId);
        }
    }

    private static void ApplySubmitProgress(ProgressViewModel progressViewModel, SubmitProgress progress) =>
        WorkflowProgressPresenter.ApplySubmitProgress(progressViewModel, progress);
}
