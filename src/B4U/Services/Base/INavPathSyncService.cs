using System;
using System.Threading.Tasks;

namespace B4U.Services.Base;

public interface INavPathSyncService
{
    Task SyncWorkspaceToDepotSelectionAsync(string localPath, Func<string, Task> navigateToDepotAsync);
    Task SyncDepotToWorkspaceSelectionAsync(string depotPath, Func<string, Task> navigateToWorkspaceAsync);
}
