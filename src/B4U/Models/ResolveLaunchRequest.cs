using System.Collections.Generic;

namespace B4U.Models;

/// <summary>
/// Describes a request to open the resolve workflow for one or more files.
/// </summary>
public sealed record ResolveLaunchRequest
{
    public IReadOnlyList<string> DepotFiles { get; init; } = [];
    public string? ChangeId { get; init; }
    public string? SourceLabel { get; init; }
}
