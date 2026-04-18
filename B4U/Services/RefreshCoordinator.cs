using System;
using System.Collections.Generic;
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
using Serilog;

namespace B4U.Services;

/// <summary>
/// Service for coordinating UI refresh operations after Perforce commands.
/// </summary>
public class RefreshCoordinator : IRefreshCoordinator
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly PendingViewModel _pendingViewModel;
    private readonly OpenedFilesGridViewModel _openedFilesGridViewModel;
    private readonly ShelvedFilesGridViewModel _shelvedFilesGridViewModel;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly HistoryToolViewModel _historyToolViewModel;
    private readonly UsersToolViewModel _usersToolViewModel;
    private readonly WorkspacesToolViewModel _workspacesToolViewModel;
    private readonly SemaphoreSlim _visibleRefreshGate = new(1, 1);

    public RefreshCoordinator(
        ILogger logger,
        PerforceService perforceService,
        PendingViewModel pendingViewModel,
        OpenedFilesGridViewModel openedFilesGridViewModel,
        ShelvedFilesGridViewModel shelvedFilesGridViewModel,
        NavToolViewModel navToolViewModel,
        HistoryToolViewModel historyToolViewModel,
        UsersToolViewModel usersToolViewModel,
        WorkspacesToolViewModel workspacesToolViewModel)
    {
        _logger = logger;
        _perforceService = perforceService;
        _pendingViewModel = pendingViewModel;
        _openedFilesGridViewModel = openedFilesGridViewModel;
        _shelvedFilesGridViewModel = shelvedFilesGridViewModel;
        _navToolViewModel = navToolViewModel;
        _historyToolViewModel = historyToolViewModel;
        _usersToolViewModel = usersToolViewModel;
        _workspacesToolViewModel = workspacesToolViewModel;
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

        return _pendingViewModel.RefreshPendingListPassiveAsync(changeIds);
    }

    /// <inheritdoc />
    public async Task RefreshOpenedAsync(string changeId)
    {
        // Only refresh if this change is currently selected in the pending view
        // TODO: May be brittle
        var currentlySelectedChange = _pendingViewModel.SelectedChange?.Change;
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

        _openedFilesGridViewModel.Update(viewModels);
    }

    /// <inheritdoc />
    public async Task RefreshShelvedAsync(string changeId)
    {
        // Only refresh if this change is currently selected in the pending view
        var currentlySelectedChange = _pendingViewModel.SelectedChange?.Change;
        if (string.IsNullOrEmpty(currentlySelectedChange) || 
            !string.Equals(currentlySelectedChange, changeId, StringComparison.OrdinalIgnoreCase))
        {
            _logger.Debug("Skipping shelved files refresh for CL {ChangeId} - not currently selected (selected: {Selected})", 
                changeId, currentlySelectedChange ?? "none");
            return;
        }

        var shelvedFiles = await _perforceService.FilesShelvedInChangeAsync(changeId);
        _shelvedFilesGridViewModel.Update(shelvedFiles.Select(sf => new PendingFileViewModel(sf)).ToList());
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
        if (tasks.Count > 0) await Task.WhenAll(tasks);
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
            _pendingViewModel.ApplyPendingStatuses(statuses);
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

        try
        {
            List<Task> refreshTasks =
            [
                _pendingViewModel.RefreshPendingListCommand.Execute().ToTask()
            ];

            if (IsVisible(_navToolViewModel))
            {
                refreshTasks.Add(_navToolViewModel.RefreshCommand.Execute().ToTask());
            }

            if (IsVisible(_historyToolViewModel))
            {
                refreshTasks.Add(_historyToolViewModel.RefreshCommand.Execute().ToTask());
            }

            if (IsVisible(_usersToolViewModel))
            {
                refreshTasks.Add(_usersToolViewModel.RefreshCommand.Execute().ToTask());
            }

            if (IsVisible(_workspacesToolViewModel))
            {
                refreshTasks.Add(_workspacesToolViewModel.RefreshCommand.Execute().ToTask());
            }

            await Task.WhenAll(refreshTasks).ConfigureAwait(false);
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

    private static bool IsVisible(ToolViewModelBase toolViewModel)
    {
        return toolViewModel.IsActive || toolViewModel.IsSelected;
    }
}
