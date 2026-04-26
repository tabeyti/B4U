using System.Collections.Generic;

namespace B4U.Models.Swarm;

/// <summary>
/// Result of a Swarm review files query.
/// </summary>
public sealed class SwarmFilesResult
{
    public IReadOnlyList<SwarmApiFileEntry> Files { get; init; } = [];
    public bool Limited { get; init; }
}
