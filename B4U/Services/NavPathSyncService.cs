using System;
using System.Linq;
using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

public sealed class NavPathSyncService : INavPathSyncService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;

    public NavPathSyncService(ILogger logger, PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }

    public async Task SyncWorkspaceToDepotSelectionAsync(string localPath, Func<string, Task> navigateToDepotAsync)
    {
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        try
        {
            var whereResult = await _perforceService.WhereAsync(localPath);
            if (whereResult != null && !whereResult.Unmap && !string.IsNullOrWhiteSpace(whereResult.DepotFile))
            {
                await navigateToDepotAsync(whereResult.DepotFile);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to sync workspace selection to depot: {LocalPath}", localPath);
        }
    }

    public async Task SyncDepotToWorkspaceSelectionAsync(string depotPath, Func<string, Task> navigateToWorkspaceAsync)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            return;
        }

        string trimmed = depotPath.TrimEnd('/');
        int slashCount = trimmed.Count(c => c == '/');
        if (slashCount < 3)
        {
            _logger.Debug("Skipping depot root path for workspace sync: {DepotPath}", depotPath);
            return;
        }

        try
        {
            var whereResult = await _perforceService.WhereAsync(depotPath);
            if (whereResult != null && !whereResult.Unmap && !string.IsNullOrWhiteSpace(whereResult.Path))
            {
                await navigateToWorkspaceAsync(whereResult.Path);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to sync depot selection to workspace: {DepotPath}", depotPath);
        }
    }
}
