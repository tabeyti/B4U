using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Service for file operations (shelve, unshelve, revert, checkout, delete shelved, reopen).
/// </summary>
public class FileOperationService : IFileOperationService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly Func<PendingViewModel> _pendingViewModelAccessor;

    public FileOperationService(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        Func<PendingViewModel> pendingViewModelAccessor)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _pendingViewModelAccessor = pendingViewModelAccessor;
    }

    public string? GetSelectedPendingChangeId()
    {
        string? selected = _pendingViewModelAccessor()?.SelectedChange?.Change;
        return string.IsNullOrWhiteSpace(selected) ? null : selected;
    }

    public async Task<string?> TryGetSinglePendingNumberedChangelistForDepotPathsAsync(IReadOnlyList<string> depotPaths)
    {
        if (depotPaths == null || depotPaths.Count == 0)
        {
            return null;
        }

        IReadOnlyList<OpenedFileRecord> opened = await _perforceService.OpenedAsync(depotPaths);
        if (opened.Count == 0)
        {
            return null;
        }

        IEnumerable<OpenedFileRecord> openedForCurrentUser = opened;
        if (!string.IsNullOrWhiteSpace(_perforceService.User))
        {
            openedForCurrentUser = openedForCurrentUser.Where(record =>
                string.Equals(record.User, _perforceService.User, StringComparison.OrdinalIgnoreCase));
        }

        List<string> changeIds = openedForCurrentUser
            .Select(record => record.Change)
            .Where(changeId =>
                !string.IsNullOrWhiteSpace(changeId)
                && !string.Equals(changeId, PendingChangeViewModel.DefaultChangeId, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return changeIds.Count == 1 ? changeIds[0] : null;
    }

    public async Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
    {
        if (depotFiles == null || depotFiles.Count == 0)
            return new CommandResult { Success = false, Message = "No files provided" };

        var targetChange = changeId ?? GetSelectedPendingChangeId();
        if (string.IsNullOrWhiteSpace(targetChange))
        {
            return new CommandResult { Success = false, Message = "Select a pending changelist to shelve to." };
        }

        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Shelve Files To CL {targetChange}");
            ShelveFilesOutcome outcome = await _perforceService.ShelveDetailedAsync(targetChange, depotFiles);
            await NotifyShelveIssuesAsync(targetChange, outcome.Issues);

            IReadOnlyList<ShelveRecord> result = outcome.ShelvedFiles;
            var plan = new RefreshPlan().AddShelved(targetChange).AddPendingList(targetChange);
            string? errorMessage = outcome.Issues
                .FirstOrDefault(issue => issue.Severity == PerforceIssueSeverity.Error)?.Message;
            var msg = result.Count == 0
                ? errorMessage ?? "No files shelved (check file states)."
                : $"Shelved {result.Count} file(s) to CL {targetChange}";
            return new CommandResult
            {
                Success = result.Count > 0,
                Message = msg,
                AffectedCount = result.Count,
                TargetChangeId = targetChange,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Shelve failed", Exception = ex, TargetChangeId = targetChange };
        }
    }

    public async Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null)
    {
        if (depotFiles == null || depotFiles.Count == 0)
            return new CommandResult { Success = false, Message = "No files provided" };

        var current = GetSelectedPendingChangeId();
        var src = sourceChangeId ?? current;
        var dst = targetChangeId ?? current;

        if (string.IsNullOrWhiteSpace(src) || string.IsNullOrWhiteSpace(dst))
        {
            return new CommandResult { Success = false, Message = "Select a pending changelist to unshelve from/to." };
        }

        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Unshelve Files From CL {src}");
            var result = await _perforceService.UnshelveAsync(src!, dst!, depotFiles);
            var plan = new RefreshPlan().AddOpened(dst!).AddShelved(src!).AddPendingList(dst!).AddPendingList(src!);
            var msg = result.Count == 0 ? "No files unshelved (check shelf and targets)." : $"Unshelved {result.Count} file(s) from {src} to {dst}";
            return new CommandResult
            {
                Success = result.Count > 0,
                Message = msg,
                AffectedCount = result.Count,
                SourceChangeId = src,
                TargetChangeId = dst,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Unshelve failed", Exception = ex, SourceChangeId = src, TargetChangeId = dst };
        }
    }

    public async Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles)
    {
        if (depotFiles == null || depotFiles.Count == 0)
            return new CommandResult { Success = false, Message = "No files provided" };

        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup("Revert Files");
            var result = await _perforceService.RevertAsync(depotFiles);
            var plan = new RefreshPlan()
                .AddOpened(GetSelectedPendingChangeId() ?? "default")
                .AddPendingList(GetSelectedPendingChangeId() ?? "default");
            var msg = result.Count == 0 ? "No files reverted (check file states)." : $"Reverted {result.Count} file(s)";
            return new CommandResult
            {
                Success = result.Count > 0,
                Message = msg,
                AffectedCount = result.Count,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Revert failed", Exception = ex };
        }
    }

    public async Task<CommandResult> RevertUnchangedFilesAsync(IReadOnlyList<string> depotFiles)
    {
        if (depotFiles == null || depotFiles.Count == 0)
            return new CommandResult { Success = false, Message = "No files provided" };

        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup("Revert Unchanged Files");
            var result = await _perforceService.RevertUnchangedAsync(depotFiles);
            string currentChange = GetSelectedPendingChangeId() ?? "default";
            var plan = new RefreshPlan()
                .AddOpened(currentChange)
                .AddPendingList(currentChange);
            var msg = result.Count == 0
                ? "No unchanged files to revert."
                : $"Reverted {result.Count} unchanged file(s).";
            return new CommandResult
            {
                Success = result.Count > 0,
                Message = msg,
                AffectedCount = result.Count,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Revert unchanged failed", Exception = ex };
        }
    }

    public async Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null)
    {
        if (depotPaths == null || depotPaths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No files provided" };
        }

        try
        {
            string targetChange = string.IsNullOrWhiteSpace(changeId) ? "default" : changeId;
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Checkout Files To CL {targetChange}");
            string? changeForCommand = string.Equals(targetChange, "default", StringComparison.OrdinalIgnoreCase)
                ? null
                : targetChange;

            IReadOnlyList<EditRecord> result = await _perforceService.EditAsync(depotPaths, changeForCommand);
            var plan = new RefreshPlan().AddOpened(targetChange).AddPendingList(targetChange);
            string msg = result.Count == 0
                ? "No files checked out (they may already be open for edit)."
                : $"Checked out {result.Count} file(s).";

            return new CommandResult
            {
                Success = result.Count > 0,
                Message = msg,
                AffectedCount = result.Count,
                TargetChangeId = targetChange,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult
            {
                Success = false,
                Message = "Checkout failed",
                Exception = ex,
                TargetChangeId = changeId
            };
        }
    }

    public async Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null)
    {
        if (localPaths == null || localPaths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No files provided" };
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
            RefreshPlan plan = new RefreshPlan()
                .AddOpened(targetChange)
                .AddPendingList(targetChange)
                .AddNavDepotFiles(await GetDepotPathsAsync(localPaths));

            return new CommandResult
            {
                Success = true,
                Message = affectedCount == 0
                    ? "No files were marked for add."
                    : $"Marked {affectedCount} file(s) for add.",
                AffectedCount = affectedCount,
                TargetChangeId = targetChange,
                Refresh = plan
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

    public async Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null)
    {
        if (depotPaths == null || depotPaths.Count == 0)
        {
            return new CommandResult { Success = false, Message = "No files provided" };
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

            return new CommandResult
            {
                Success = true,
                Message = affectedCount == 0
                    ? "No files were marked for delete."
                    : $"Marked {affectedCount} file(s) for delete.",
                AffectedCount = affectedCount,
                TargetChangeId = targetChange,
                Refresh = new RefreshPlan()
                    .AddOpened(targetChange)
                    .AddPendingList(targetChange)
                    .AddNavDepotFiles(depotPaths)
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

    public async Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
    {
        if (depotFiles == null || depotFiles.Count == 0)
            return new CommandResult { Success = false, Message = "No files provided" };

        var targetChange = changeId ?? GetSelectedPendingChangeId();
        if (string.IsNullOrWhiteSpace(targetChange))
        {
            return new CommandResult { Success = false, Message = "Select a pending changelist to delete shelved files from." };
        }

        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Delete Shelved Files From CL {targetChange}");
            DeleteShelvedFilesOutcome outcome = await _perforceService.DeleteShelvedFilesDetailedAsync(targetChange, depotFiles);
            foreach (PerforceIssue issue in outcome.Issues)
            {
                string title = issue.Target == null ? "Delete Shelved Files" : $"Delete Shelved ({issue.Target})";
                switch (issue.Severity)
                {
                    case PerforceIssueSeverity.Warning:
                        await _notificationService.NotifyWarning(issue.Message, title);
                        break;
                    case PerforceIssueSeverity.Info:
                        await _notificationService.NotifyInfo(issue.Message, title);
                        break;
                    default:
                        await _notificationService.NotifyError(issue.Message, title);
                        break;
                }
            }

            IReadOnlyList<ShelveRecord> result = outcome.DeletedFiles;
            var plan = new RefreshPlan().AddShelved(targetChange).AddPendingList(targetChange);
            var msg = result.Count == 0 ? "No files deleted (check shelf)." : $"Deleted {result.Count} shelved file(s) from CL {targetChange}";
            return new CommandResult
            {
                Success = result.Count > 0,
                Message = msg,
                AffectedCount = result.Count,
                TargetChangeId = targetChange,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Delete shelved files failed", Exception = ex, TargetChangeId = targetChange };
        }
    }

    public async Task<CommandResult> ReopenFilesToChangeAsync(
        IReadOnlyList<string> depotFiles,
        string targetChangeId,
        string? sourceChangeId = null)
    {
        if (depotFiles == null || depotFiles.Count == 0)
            return new CommandResult { Success = false, Message = "No files provided" };
        if (string.IsNullOrWhiteSpace(targetChangeId))
        {
            return new CommandResult { Success = false, Message = "Invalid changelist." };
        }

        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Move Files To CL {targetChangeId}");
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            int movedCount = await _perforceService.ReopenCountAsync(targetChangeId, depotFiles);
            stopwatch.Stop();
            _logger.Information(
                "[Perf] ReopenFilesToChangeAsync reopen completed in {ElapsedMs}ms. TargetChange={TargetChangeId} RequestedFiles={RequestedFiles} MovedFiles={MovedFiles}",
                stopwatch.ElapsedMilliseconds,
                targetChangeId,
                depotFiles.Count,
                movedCount);

            string? selectedChangeId = GetSelectedPendingChangeId();
            string? src = string.IsNullOrWhiteSpace(sourceChangeId) ? selectedChangeId : sourceChangeId;
            var plan = new RefreshPlan().AddOpened(targetChangeId).AddPendingList(targetChangeId);
            if (!string.IsNullOrWhiteSpace(src) && !string.Equals(src, targetChangeId, StringComparison.OrdinalIgnoreCase))
            {
                plan.AddOpened(src).AddPendingList(src);
            }

            if (!string.IsNullOrWhiteSpace(selectedChangeId))
            {
                plan.AddOpened(selectedChangeId).AddPendingList(selectedChangeId);
            }

            var msg = movedCount == 0 ? "No files moved (check file states)." : $"Moved {movedCount} file(s) to CL {targetChangeId}";
            return new CommandResult
            {
                Success = movedCount > 0,
                Message = msg,
                AffectedCount = movedCount,
                SourceChangeId = src,
                TargetChangeId = targetChangeId,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Reopen failed", Exception = ex, TargetChangeId = targetChangeId, 
                SourceChangeId = GetSelectedPendingChangeId() };
        }
    }

    public async Task<CommandResult> ShelveAllFilesInChangeAsync(string changeId)
    {
        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Shelve All Files In CL {changeId}");
            var opened = await _perforceService.OpenedAsync(changeId);
            var files = opened.Select(o => o.DepotFile).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
            if (files.Count == 0)
            {
                return new CommandResult { Success = false, Message = $"No opened files in CL {changeId}." };
            }

            ShelveFilesOutcome outcome = await _perforceService.ShelveDetailedAsync(changeId, files);
            await NotifyShelveIssuesAsync(changeId, outcome.Issues);

            IReadOnlyList<ShelveRecord> shelved = outcome.ShelvedFiles;
            var plan = new RefreshPlan().AddShelved(changeId).AddPendingList(changeId);
            string? errorMessage = outcome.Issues
                .FirstOrDefault(issue => issue.Severity == PerforceIssueSeverity.Error)?.Message;
            var msg = shelved.Count == 0
                ? errorMessage ?? "No files shelved."
                : $"Shelved {shelved.Count} file(s) in CL {changeId}";
            return new CommandResult
            {
                Success = shelved.Count > 0,
                Message = msg,
                AffectedCount = shelved.Count,
                TargetChangeId = changeId,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Shelve all failed", Exception = ex, TargetChangeId = changeId };
        }
    }

    public async Task<CommandResult> RevertAllFilesInChangeAsync(string changeId)
    {
        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Revert All Files In CL {changeId}");
            var opened = await _perforceService.OpenedAsync(changeId);
            var files = opened.Select(o => o.DepotFile).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
            if (files.Count == 0)
            {
                return new CommandResult { Success = false, Message = $"No opened files in CL {changeId}." };
            }

            var reverted = await _perforceService.RevertAsync(files);
            var plan = new RefreshPlan().AddOpened(changeId).AddPendingList(changeId);
            var msg = reverted.Count == 0 ? "No files reverted." : $"Reverted {reverted.Count} file(s) in CL {changeId}";
            return new CommandResult
            {
                Success = reverted.Count > 0,
                Message = msg,
                AffectedCount = reverted.Count,
                TargetChangeId = changeId,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Revert all failed", Exception = ex, TargetChangeId = changeId };
        }
    }

    public async Task<CommandResult> RevertAllUnchangedFilesInChangeAsync(string changeId)
    {
        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Revert Unchanged Files In CL {changeId}");
            var opened = await _perforceService.OpenedAsync(changeId);
            var files = opened.Select(o => o.DepotFile).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
            if (files.Count == 0)
            {
                return new CommandResult { Success = false, Message = $"No opened files in CL {changeId}." };
            }

            var reverted = await _perforceService.RevertUnchangedAsync(files);
            var plan = new RefreshPlan().AddOpened(changeId).AddPendingList(changeId);
            var msg = reverted.Count == 0 ? "No unchanged files to revert." : $"Reverted {reverted.Count} unchanged file(s) in CL {changeId}";
            return new CommandResult
            {
                Success = reverted.Count > 0,
                Message = msg,
                AffectedCount = reverted.Count,
                TargetChangeId = changeId,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult { Success = false, Message = "Revert unchanged failed", Exception = ex, TargetChangeId = changeId };
        }
    }

    public async Task<CommandResult> DeleteAllShelvedFilesInChangeAsync(string changeId)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return new CommandResult { Success = false, Message = "No changelist provided." };
        }

        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Delete All Shelved Files In CL {changeId}");
            var result = await _perforceService.DeleteAllShelvedFilesAsync(changeId);
            var plan = new RefreshPlan().AddShelved(changeId).AddOpened(changeId).AddPendingList(changeId);
            var message = result.Count == 0
                ? $"No shelved files deleted for CL {changeId}."
                : $"Deleted {result.Count} shelved file(s) from CL {changeId}.";

            return new CommandResult
            {
                Success = result.Count > 0,
                Message = message,
                AffectedCount = result.Count,
                TargetChangeId = changeId,
                Refresh = plan
            };
        }
        catch (Exception ex)
        {
            return new CommandResult
            {
                Success = false,
                Message = "Delete all shelved files failed",
                Exception = ex,
                TargetChangeId = changeId
            };
        }
    }

    public async Task<CommandResult> DeleteChangelistsAsync(IReadOnlyList<string> changeIds)
    {
        if (changeIds == null || changeIds.Count == 0)
            return new CommandResult { Success = false, Message = "No changelists provided." };

        using IDisposable commandGroup = _perforceService.BeginCommandGroup("Delete Changelists");
        var outcome = await _perforceService.DeleteChangesDetailedAsync(changeIds);
        int numSuccess = outcome.DeletedChangeIds.Count;

        var refreshPlan = new RefreshPlan();
        foreach (string changeId in outcome.DeletedChangeIds)
        {
            refreshPlan.AddPendingList(changeId);
        }

        foreach (var issue in outcome.Issues)
        {
            string title = issue.Target == null ? "Delete Changelist" : $"Delete CL {issue.Target}";
            switch (issue.Severity)
            {
                case PerforceIssueSeverity.Warning:
                    await _notificationService.NotifyWarning(issue.Message, title);
                    break;
                case PerforceIssueSeverity.Info:
                    await _notificationService.NotifyInfo(issue.Message, title);
                    break;
                default:
                    await _notificationService.NotifyError(issue.Message, title);
                    break;
            }
        }

        return new CommandResult
        {
            Success = numSuccess > 0,
            Message = numSuccess == changeIds.Count ? $"Deleted {numSuccess} changelist(s)." : $"Deleted {numSuccess}/{changeIds.Count} changelist(s).",
            AffectedCount = numSuccess,
            Refresh = refreshPlan
        };
    }

    private async Task NotifyShelveIssuesAsync(string changeId, IReadOnlyList<PerforceIssue> issues)
    {
        if (issues.Count == 0)
        {
            return;
        }

        bool isSwarmValidationFailure = HasSwarmShelveValidationFailure(issues);
        if (isSwarmValidationFailure)
        {
            await _notificationService.NotifyError(
                "Perforce server-side Swarm validation failed during shelve. The server could not contact or validate against Swarm. Check the Swarm trigger/container configuration and try again.",
                "Swarm Validation Failed");
        }

        foreach (PerforceIssue issue in issues)
        {
            string title = issue.Target == null ? $"Shelve ({changeId})" : $"Shelve ({issue.Target})";
            switch (issue.Severity)
            {
                case PerforceIssueSeverity.Warning:
                    await _notificationService.NotifyWarning(issue.Message, title);
                    break;
                case PerforceIssueSeverity.Info:
                    await _notificationService.NotifyInfo(issue.Message, title);
                    break;
                default:
                    await _notificationService.NotifyError(issue.Message, title);
                    break;
            }
        }
    }

    private static bool HasSwarmShelveValidationFailure(IEnumerable<PerforceIssue> issues)
    {
        bool hasShelveValidationFailed = false;
        bool hasSwarmValidationFailed = false;

        foreach (PerforceIssue issue in issues)
        {
            if (string.IsNullOrWhiteSpace(issue.Message))
            {
                continue;
            }

            if (issue.Message.Contains("shelve validation failed", StringComparison.OrdinalIgnoreCase))
            {
                hasShelveValidationFailed = true;
            }

            if (issue.Message.Contains("swarm", StringComparison.OrdinalIgnoreCase)
                && issue.Message.Contains("validation failed", StringComparison.OrdinalIgnoreCase))
            {
                hasSwarmValidationFailed = true;
            }
        }

        return hasShelveValidationFailed && hasSwarmValidationFailed;
    }

    private static int CountNonEmptyLines(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return 0;
        }

        return output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private async Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths)
    {
        if (localPaths.Count == 0)
        {
            return [];
        }

        IReadOnlyList<WhereRecord> whereRecords = await _perforceService.WhereAsync(localPaths);
        return whereRecords
            .Where(record => !record.Unmap && !string.IsNullOrWhiteSpace(record.DepotFile))
            .Select(record => record.DepotFile)
            .ToList();
    }
}
