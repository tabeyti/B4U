using System.Collections.Generic;

namespace B4U.Models.Swarm;

/// <summary>
/// Result of a Swarm review list query including pagination info.
/// </summary>
public sealed class SwarmReviewListResult
{
    public IReadOnlyList<SwarmApiReviewDetail> Reviews { get; init; } = [];
    public int? LastSeen { get; init; }
    public int TotalCount { get; init; }
}
