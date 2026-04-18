using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Service for coordinating UI refresh operations after Perforce commands.
/// </summary>
public interface IRefreshCoordinator
{
    /// <summary>
    /// Refresh OpenedFiles and ShelvedFiles grids for the provided change id.
    /// </summary>
    Task RefreshPendingGridsAsync(string changeId);

    /// <summary>
    /// Refreshes the pending changelist browser using passive in-place reconciliation.
    /// </summary>
    Task RefreshPendingListAsync(IReadOnlyCollection<string> changeIds);

    /// <summary>
    /// Applies all the refresh operations defined in the refresh plan.
    /// Refreshes both opened and shelved files for the specified change IDs.
    /// </summary>
    /// <param name="plan">The refresh plan containing change IDs to refresh, or null if no refresh is needed</param>
    Task ApplyRefreshPlanAsync(RefreshPlan? plan);

    /// <summary>
    /// Refreshes unresolved/opened status badges for the specified pending changelists.
    /// </summary>
    Task RefreshPendingStatusesAsync(IReadOnlyCollection<string> changeIds);

    /// <summary>
    /// Refresh the opened files grid for the specified change id.
    /// </summary>
    Task RefreshOpenedAsync(string changeId);

    /// <summary>
    /// Refresh the shelved files grid for the specified change id.
    /// </summary>
    Task RefreshShelvedAsync(string changeId);

    /// <summary>
    /// Refreshes the visible workspace-aware tools using the shared global refresh path.
    /// </summary>
    Task RefreshVisibleToolsAsync();
}
