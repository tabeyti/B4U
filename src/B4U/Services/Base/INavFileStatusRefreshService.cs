using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using B4U.ViewModels.Tools;

namespace B4U.Services.Base;

public interface INavFileStatusRefreshService
{
    Task RefreshDepotFileStatusesAsync(
        IReadOnlyList<string> depotFiles,
        ObservableCollection<NavTreeItemViewModel> depotRootItems);

    Task RefreshWorkspaceFileStatusesAsync(
        IReadOnlyList<string> depotFiles,
        ObservableCollection<WorkspacesTreeItemViewModel> workspaceRootItems);
}
