using B4U.Extensions;
using B4U.Perforce.Records;
using System.Collections.Generic;

namespace B4U.Models.Pending;

public sealed class PendingRefreshSnapshot
{
    public required IReadOnlyList<ChangeRecord> Changes { get; init; }
    public required IReadOnlyDictionary<string, PendingChangeStatusInfo> StatusInfos { get; init; }
    public required IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?> SwarmStatuses { get; init; }
}
