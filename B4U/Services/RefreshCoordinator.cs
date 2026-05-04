using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Extensions;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using Splat;
using ILogger = Serilog.ILogger;

namespace B4U.Services;

/// <summary>
/// Service for coordinating UI refresh operations after Perforce commands.
/// </summary>
public class RefreshCoordinator : IRefreshCoordinator
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly SemaphoreSlim _visibleRefreshGate = new(1, 1);

    public RefreshCoordinator(
        ILogger logger,
        PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }

    /// <inheritdoc />
    public async Task RefreshPendingGridsAsync(string changeId)
    {
        try
        {
            Task refreshPendingTask = RefreshPendingListAsync([changeId]);
            Task refreshOpenedTask = RefreshOpenedAsync(changeId);
            Task refreshShelvedTask = RefreshShelvedAsync(changeId);
            Task refreshStatusTask = RefreshPendingStatusesAsync([changeId]);
            await Task.WhenAll(refreshPendingTask, refreshOpenedTask, refreshShelvedTask, refreshStatusTask);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to refresh pending grids for CL {Change}", changeId);
        }
    }

    /// <inheritdoc />
    public Task RefreshPendingListAsync(IReadOnlyCollection<string> changeIds)
    {
        if (changeIds == null || changeIds.Count == 0)
        {
            return Task.CompletedTask;
        }

        return GetPendingViewModel().RefreshPendingListPassiveAsync(changeIds);
    }

    /// <inheritdoc />
    public async Task RefreshOpenedAsync(string changeId)
    {
        // Only refresh if this change is currently selected in the pending view
        // TODO: May be brittle
        PendingViewModel pendingViewModel = GetPendingViewModel();
        var currentlySelectedChange = pendingViewModel.SelectedChange?.Change;
        if (string.IsNullOrEmpty(currentlySelectedChange) || 
            !string.Equals(currentlySelectedChange, changeId, StringComparison.OrdinalIgnoreCase))
        {
            _logger.Debug("Skipping opened files refresh for CL {ChangeId} - not currently selected (selected: {Selected})", 
                changeId, currentlySelectedChange ?? "none");
            return;
        }

        // Use fstat -Rco to get opened files with full metadata (like P4V does)
        var openedFstatRecords = await _perforceService.GetOpenedFilesInChangeAsync(changeId);
        IReadOnlyList<B4U.Perforce.Records.FStatRecord> unresolvedFiles = await _perforceService.GetUnresolvedFilesInChangeAsync(changeId);
        
        // Build lookup for unresolved files
        HashSet<string> unresolvedDepotFiles = unresolvedFiles
            .Where(record => !string.IsNullOrWhiteSpace(record.DepotFile))
            .Select(record => record.DepotFile)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Create view models from fstat records, deriving out-of-date from headRev > haveRev
        List<PendingFileViewModel> viewModels = openedFstatRecords
            .Select(fstat =>
            {
                var vm = new PendingFileViewModel
                {
                    DepotFile = fstat.DepotFile,
                    Action = fstat.Action,
                    Type = fstat.HeadType,
                    Change = changeId,
                    ClientFile = fstat.ClientFile,
                    LocalPath = fstat.Path,
                    BaseRevision = fstat.HaveRev,
                    HeadRevision = fstat.HeadRev,
                    IsShelved = false
                };

                // Set unresolved status
                if (unresolvedDepotFiles.Contains(fstat.DepotFile))
                {
                    vm.IsUnresolved = true;
                }

                // Derive out-of-date from headRev > haveRev (no separate P4 call needed)
                if (fstat.HeadRev > fstat.HaveRev)
                {
                    vm.IsOutOfDate = true;
                }

                return vm;
            })
            .ToList();

        GetOpenedFilesGridViewModel().Update(viewModels);
    }

    /// <inheritdoc />
    public async Task RefreshShelvedAsync(string changeId)
    {
        // Only refresh if this change is currently selected in the pending view
        PendingViewModel pendingViewModel = GetPendingViewModel();
        var currentlySelectedChange = pendingViewModel.SelectedChange?.Change;
        if (string.IsNullOrEmpty(currentlySelectedChange) || 
            !string.Equals(currentlySelectedChange, changeId, StringComparison.OrdinalIgnoreCase))
        {
            _logger.Debug("Skipping shelved files refresh for CL {ChangeId} - not currently selected (selected: {Selected})", 
                changeId, currentlySelectedChange ?? "none");
            return;
        }

        var shelvedFiles = await _perforceService.FilesShelvedInChangeAsync(changeId);
        GetShelvedFilesGridViewModel().Update(shelvedFiles.Select(sf => new PendingFileViewModel(sf)).ToList());
    }

    /// <inheritdoc />
    public async Task ApplyRefreshPlanAsync(RefreshPlan? plan)
    {
        if (plan == null) return;
        if (plan.PendingListChanges.Count > 0)
        {
            await RefreshPendingListAsync(plan.PendingListChanges);
        }

        var tasks = new List<Task>();
        foreach (var cid in plan.OpenedChanges) tasks.Add(RefreshOpenedAsync(cid));
        foreach (var cid in plan.ShelvedChanges) tasks.Add(RefreshShelvedAsync(cid));
        if (plan.PendingStatusChanges.Count > 0)
        {
            tasks.Add(RefreshPendingStatusesAsync(plan.PendingStatusChanges));
        }
        if (plan.NavDepotFiles.Count > 0)
        {
            tasks.Add(RefreshNavFileStatusesAsync(plan.NavDepotFiles.ToList()));
        }
        if (tasks.Count > 0) await Task.WhenAll(tasks);
    }

    /// <summary>
    /// Refreshes Nav tool file statuses for the specified depot files.
    /// </summary>
    private async Task RefreshNavFileStatusesAsync(IReadOnlyList<string> depotFiles)
    {
        try
        {
            NavToolViewModel navToolViewModel = GetNavToolViewModel();
            await navToolViewModel.RefreshFileStatusesAsync(depotFiles);
            await navToolViewModel.RefreshWorkspaceFileStatusesAsync(depotFiles);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh Nav file statuses");
        }
    }

    /// <inheritdoc />
    public async Task RefreshPendingStatusesAsync(IReadOnlyCollection<string> changeIds)
    {
        if (changeIds == null || changeIds.Count == 0)
        {
            return;
        }

        try
        {
            Dictionary<string, PendingChangeStatusInfo> statuses =
                await _perforceService.GetPendingChangeStatusBatchAsync(changeIds.ToList()).ConfigureAwait(false);
            GetPendingViewModel().ApplyPendingStatuses(statuses);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to refresh pending statuses");
        }
    }

    /// <inheritdoc />
    public async Task RefreshVisibleToolsAsync()
    {
        if (!await _visibleRefreshGate.WaitAsync(0).ConfigureAwait(false))
        {
            _logger.Debug("Visible tool refresh skipped because another refresh is already in progress");
            return;
        }

        Stopwatch totalSw = Stopwatch.StartNew();
        try
        {
            PendingViewModel pendingViewModel = GetPendingViewModel();
            NavToolViewModel navToolViewModel = GetNavToolViewModel();
            HistoryToolViewModel historyToolViewModel = GetHistoryToolViewModel();
            UsersToolViewModel usersToolViewModel = GetUsersToolViewModel();
            WorkspacesToolViewModel workspacesToolViewModel = GetWorkspacesToolViewModel();

            List<(string Name, Task Task)> refreshTasks =
            [
                ("Pending", TimedRefreshAsync("Pending", () => pendingViewModel.RefreshPendingListCommand.Execute().ToTask()))
            ];

            if (IsVisible(navToolViewModel))
            {
                refreshTasks.Add(("Nav", TimedRefreshAsync("Nav", () => navToolViewModel.RefreshCommand.Execute().ToTask())));
            }

            if (IsVisible(historyToolViewModel))
            {
                refreshTasks.Add(("History", TimedRefreshAsync("History", () => historyToolViewModel.RefreshCommand.Execute().ToTask())));
            }

            if (IsVisible(usersToolViewModel))
            {
                refreshTasks.Add(("Users", TimedRefreshAsync("Users", () => usersToolViewModel.RefreshCommand.Execute().ToTask())));
            }

            if (IsVisible(workspacesToolViewModel))
            {
                refreshTasks.Add(("Workspaces", TimedRefreshAsync("Workspaces", () => workspacesToolViewModel.RefreshCommand.Execute().ToTask())));
            }

            await Task.WhenAll(refreshTasks.Select(t => t.Task)).ConfigureAwait(false);

            totalSw.Stop();
            _logger.Information("[Perf] RefreshVisibleTools completed in {ElapsedMs}ms ({ToolCount} tools)",
                totalSw.ElapsedMilliseconds, refreshTasks.Count);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to refresh visible tools");
        }
        finally
        {
            _visibleRefreshGate.Release();
        }
    }

    private async Task TimedRefreshAsync(string toolName, Func<Task> refreshAction)
    {
        Stopwatch sw = Stopwatch.StartNew();
        try
        {
            await refreshAction().ConfigureAwait(false);
        }
        finally
        {
            sw.Stop();
            _logger.Information("[Perf] {Tool} refresh completed in {ElapsedMs}ms", toolName, sw.ElapsedMilliseconds);
        }
    }

    private static bool IsVisible(ToolViewModelBase toolViewModel)
    {
        return toolViewModel.IsActive || toolViewModel.IsSelected;
    }

    private static PendingViewModel GetPendingViewModel() =>
        Locator.Current.GetService<PendingViewModel>() ?? throw new InvalidOperationException("Unable to resolve Pending tool.");

    private static OpenedFilesGridViewModel GetOpenedFilesGridViewModel() =>
        Locator.Current.GetService<OpenedFilesGridViewModel>() ?? throw new InvalidOperationException("Unable to resolve Opened Files grid.");

    private static ShelvedFilesGridViewModel GetShelvedFilesGridViewModel() =>
        Locator.Current.GetService<ShelvedFilesGridViewModel>() ?? throw new InvalidOperationException("Unable to resolve Shelved Files grid.");

    private static NavToolViewModel GetNavToolViewModel() =>
        Locator.Current.GetService<NavToolViewModel>() ?? throw new InvalidOperationException("Unable to resolve Navigator tool.");

    private static HistoryToolViewModel GetHistoryToolViewModel() =>
        Locator.Current.GetService<HistoryToolViewModel>() ?? throw new InvalidOperationException("Unable to resolve History tool.");

    private static UsersToolViewModel GetUsersToolViewModel() =>
        Locator.Current.GetService<UsersToolViewModel>() ?? throw new InvalidOperationException("Unable to resolve Users tool.");

    private static WorkspacesToolViewModel GetWorkspacesToolViewModel() =>
        Locator.Current.GetService<WorkspacesToolViewModel>() ?? throw new InvalidOperationException("Unable to resolve Workspaces tool.");
}
