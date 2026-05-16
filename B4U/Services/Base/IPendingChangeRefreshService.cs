using B4U.Extensions;
using B4U.Models.Pending;
using B4U.ViewModels.Tools.Pending;
using System.Collections.Generic;

namespace B4U.Services.Base;

public interface IPendingChangeRefreshService
{
    void ApplyPendingStatuses(
        IList<PendingChangeViewModel> pendingChanges,
        IReadOnlyDictionary<string, PendingChangeStatusInfo> statuses);

    void ReplacePendingChanges(
        IList<PendingChangeViewModel> pendingChanges,
        PendingRefreshSnapshot snapshot);

    void ReconcilePendingChanges(
        IList<PendingChangeViewModel> pendingChanges,
        PendingRefreshSnapshot snapshot);

    void ApplySwarmStatuses(
        IList<PendingChangeViewModel> pendingChanges,
        IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?> swarmStatuses);
}
