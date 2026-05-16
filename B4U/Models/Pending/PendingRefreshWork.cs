using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Models.Pending;

public sealed class PendingRefreshWork
{
    public required PendingRefreshSnapshot Snapshot { get; init; }
    public required Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> SwarmStatusesTask { get; init; }
}
