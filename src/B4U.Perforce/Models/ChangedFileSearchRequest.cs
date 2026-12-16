namespace B4U.Perforce.Models;

/// <summary>
/// Low-level request for matching files in a bounded set of exact changelists.
/// </summary>
public sealed record ChangedFileSearchRequest
{
    /// <summary>
    /// Gets filespecs whose revision specifiers identify exact changelists.
    /// </summary>
    public IReadOnlyList<string> FileSpecs { get; init; } = [];

    /// <summary>
    /// Gets whether pathname matching should ignore case.
    /// </summary>
    public bool IgnoreCase { get; init; } = true;
}
