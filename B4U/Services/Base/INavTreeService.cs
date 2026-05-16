using System.Collections.Generic;
using System.Collections.ObjectModel;
using B4U.Perforce.Records;
using B4U.ViewModels.Tools;

namespace B4U.Services.Base;

public interface INavTreeService
{
    void ReconcileDepotRootItems(
        ObservableCollection<NavTreeItemViewModel> depotRootItems,
        IReadOnlyList<DepotRecord> depots);

    void ReconcileWorkspaceRoot(
        ObservableCollection<WorkspacesTreeItemViewModel> workspaceRootItems,
        string clientRoot);
}
