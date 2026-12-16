namespace B4U.Perforce.Models;

/// <summary>
/// Low-level request for searching changelists with <c>p4 changes</c>.
/// </summary>
public sealed record ChangeSearchRequest
{
    /// <summary>
    /// Gets the normalized Perforce filespec. May include a revision range.
    /// </summary>
    public string FileSpec { get; init; } = "//...";

    /// <summary>
    /// Gets the exact changelist IDs to fetch with <c>-e</c>.
    /// </summary>
    public IReadOnlyList<string> ExactChangeIds { get; init; } = [];

    /// <summary>
    /// Gets the maximum number of results for non-exact searches.
    /// </summary>
    public int MaxResults { get; init; } = 500;

    /// <summary>
    /// Gets the Perforce status filter, such as submitted, pending, or shelved.
    /// </summary>
    public string? Status { get; init; } = "submitted";

    /// <summary>
    /// Gets the Perforce user filter.
    /// </summary>
    public string? User { get; init; }

    /// <summary>
    /// Gets the Perforce client/workspace filter.
    /// </summary>
    public string? Client { get; init; }

    /// <summary>
    /// Gets whether integrated changes should be included.
    /// </summary>
    public bool IncludeIntegratedChanges { get; init; }

    /// <summary>
    /// Gets whether full descriptions should be requested.
    /// </summary>
    public bool FullDescriptions { get; init; }

    /// <summary>
    /// Gets whether preview-length descriptions should be requested.
    /// </summary>
    public bool PreviewDescriptions { get; init; } = true;

    /// <summary>
    /// Gets whether full timestamps should be requested.
    /// </summary>
    public bool IncludeTime { get; init; } = true;
}
