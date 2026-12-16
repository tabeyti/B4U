using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools;

namespace B4U.Services;

public sealed class NavTreeService : INavTreeService
{
    private readonly PerforceService _perforceService;

    public NavTreeService(PerforceService perforceService)
    {
        _perforceService = perforceService;
    }

    public void ReconcileDepotRootItems(
        ObservableCollection<NavTreeItemViewModel> depotRootItems,
        IReadOnlyList<DepotRecord> depots)
    {
        Dictionary<string, NavTreeItemViewModel> existingByPath = depotRootItems
            .Where(item => !string.IsNullOrWhiteSpace(item.Path))
            .ToDictionary(item => item.Path, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingPaths = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < depots.Count; index++)
        {
            DepotRecord incoming = depots[index];
            string path = $"//{incoming.Name}";
            incomingPaths.Add(path);
            if (existingByPath.TryGetValue(path, out NavTreeItemViewModel? existing))
            {
                existing.UpdateFrom(incoming);
                int currentIndex = depotRootItems.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    depotRootItems.Move(currentIndex, index);
                }
            }
            else
            {
                depotRootItems.Insert(index, new NavTreeItemViewModel(incoming, _perforceService));
            }
        }

        for (int index = depotRootItems.Count - 1; index >= 0; index--)
        {
            if (!incomingPaths.Contains(depotRootItems[index].Path))
            {
                depotRootItems.RemoveAt(index);
            }
        }
    }

    public void ReconcileWorkspaceRoot(
        ObservableCollection<WorkspacesTreeItemViewModel> workspaceRootItems,
        string clientRoot)
    {
        if (workspaceRootItems.Count == 0)
        {
            workspaceRootItems.Add(new WorkspacesTreeItemViewModel(clientRoot, _perforceService));
            return;
        }

        WorkspacesTreeItemViewModel rootItem = workspaceRootItems[0];
        if (!string.Equals(rootItem.LocalPath, clientRoot, StringComparison.OrdinalIgnoreCase))
        {
            workspaceRootItems.Clear();
            workspaceRootItems.Add(new WorkspacesTreeItemViewModel(clientRoot, _perforceService));
            return;
        }

        rootItem.UpdateFrom(new DirectoryInfo(clientRoot), isRoot: true);
    }
}
