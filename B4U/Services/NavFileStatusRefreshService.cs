using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using Serilog;

namespace B4U.Services;

public sealed class NavFileStatusRefreshService : INavFileStatusRefreshService
{
    private const int MaxConcurrentStatusRefreshes = 4;

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;

    public NavFileStatusRefreshService(ILogger logger, PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }

    public async Task RefreshDepotFileStatusesAsync(
        IReadOnlyList<string> depotFiles,
        ObservableCollection<NavTreeItemViewModel> depotRootItems)
    {
        if (depotFiles.Count == 0)
        {
            return;
        }

        try
        {
            _logger.Debug("Refreshing file statuses for {Count} files after sync", depotFiles.Count);

            List<(NavTreeItemViewModel Item, string DepotFile)> refreshTargets = [];
            HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);

            foreach (string depotFile in depotFiles)
            {
                if (!seenPaths.Add(depotFile))
                {
                    continue;
                }

                NavTreeItemViewModel? item = FindTreeItemByPathRecursive(depotRootItems, depotFile);
                if (item == null)
                {
                    continue;
                }

                refreshTargets.Add((item, depotFile));
            }

            if (refreshTargets.Count == 0)
            {
                return;
            }

            _logger.Debug(
                "Refreshing nav file statuses with up to {MaxConcurrency} parallel fstat requests for {Count} visible files",
                MaxConcurrentStatusRefreshes,
                refreshTargets.Count);

            List<(NavTreeItemViewModel Item, FStatRecord? Record)> refreshResults = [];
            foreach ((NavTreeItemViewModel Item, string DepotFile)[] batch in refreshTargets.Chunk(MaxConcurrentStatusRefreshes))
            {
                (NavTreeItemViewModel Item, FStatRecord? Record)[] batchResults = await Task
                    .WhenAll(batch.Select(LoadDepotStatusForRefreshAsync));

                refreshResults.AddRange(batchResults);
            }

            foreach ((NavTreeItemViewModel item, FStatRecord? fstat) in refreshResults)
            {
                if (fstat != null)
                {
                    item.IsOutOfDate = fstat.HaveRev > 0 && fstat.HaveRev < fstat.HeadRev;
                    item.IsCheckedOut = !string.IsNullOrEmpty(fstat.Action);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing file statuses after sync");
        }
    }

    public async Task RefreshWorkspaceFileStatusesAsync(
        IReadOnlyList<string> depotFiles,
        ObservableCollection<WorkspacesTreeItemViewModel> workspaceRootItems)
    {
        if (depotFiles.Count == 0 || workspaceRootItems.Count == 0)
        {
            return;
        }

        try
        {
            _logger.Debug("Refreshing workspace file statuses for {Count} depot files", depotFiles.Count);

            List<(WorkspacesTreeItemViewModel Item, string DepotFile)> refreshTargets = [];
            HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);

            foreach (string depotFile in depotFiles)
            {
                if (!seenPaths.Add(depotFile))
                {
                    continue;
                }

                WorkspacesTreeItemViewModel? item = FindWorkspaceItemByDepotPathRecursive(workspaceRootItems, depotFile);
                if (item == null)
                {
                    continue;
                }

                refreshTargets.Add((item, depotFile));
            }

            if (refreshTargets.Count == 0)
            {
                return;
            }

            _logger.Debug("Refreshing {Count} workspace items", refreshTargets.Count);

            List<string> depotPaths = refreshTargets.Select(t => t.DepotFile).ToList();
            IReadOnlyList<FStatRecord> fstatRecords = await _perforceService.FstatAsync(depotPaths).ConfigureAwait(false);

            Dictionary<string, FStatRecord> fstatByDepotPath = fstatRecords
                .Where(r => !string.IsNullOrWhiteSpace(r.DepotFile))
                .ToDictionary(r => r.DepotFile, StringComparer.OrdinalIgnoreCase);

            foreach ((WorkspacesTreeItemViewModel item, string depotFile) in refreshTargets)
            {
                if (fstatByDepotPath.TryGetValue(depotFile, out FStatRecord? fstat))
                {
                    item.IsCheckedOut = !string.IsNullOrWhiteSpace(fstat.Action);
                    item.IsOutOfDate = fstat.HaveRev > 0 && fstat.HaveRev < fstat.HeadRev;
                    item.IsNeedsResolve = !string.IsNullOrWhiteSpace(fstat.Unresolved);
                }
                else
                {
                    item.IsCheckedOut = false;
                    item.IsNeedsResolve = false;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing workspace file statuses");
        }
    }

    private async Task<(NavTreeItemViewModel Item, FStatRecord? Record)> LoadDepotStatusForRefreshAsync(
        (NavTreeItemViewModel Item, string DepotFile) refreshTarget)
    {
        IReadOnlyList<FStatRecord> statuses = await _perforceService.FstatAsync(refreshTarget.DepotFile).ConfigureAwait(false);
        return (refreshTarget.Item, statuses.FirstOrDefault());
    }

    private static WorkspacesTreeItemViewModel? FindWorkspaceItemByDepotPathRecursive(
        ObservableCollection<WorkspacesTreeItemViewModel> items,
        string depotPath)
    {
        foreach (WorkspacesTreeItemViewModel item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.DepotPath)
                && item.DepotPath.Equals(depotPath, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }

            if (item.HasLoadedChildren && item.Children.Count > 0)
            {
                WorkspacesTreeItemViewModel? found = FindWorkspaceItemByDepotPathRecursive(item.Children, depotPath);
                if (found != null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static NavTreeItemViewModel? FindTreeItemByPathRecursive(
        ObservableCollection<NavTreeItemViewModel> items,
        string depotPath)
    {
        foreach (NavTreeItemViewModel item in items)
        {
            if (item.Path.Equals(depotPath, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }

            if (item.HasLoadedChildren && item.Children.Count > 0)
            {
                NavTreeItemViewModel? found = FindTreeItemByPathRecursive(item.Children, depotPath);
                if (found != null)
                {
                    return found;
                }
            }
        }

        return null;
    }
}
