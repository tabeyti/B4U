namespace B4U.Perforce.Models;

/// <summary>
/// Low-level request for a bounded <c>p4 files</c> search.
/// </summary>
public sealed record FileSearchRequest
{
    /// <summary>
    /// Gets the normalized filespec containing the file-name pattern and optional revision range.
    /// </summary>
    public string FileSpec { get; init; } = string.Empty;

    /// <summary>
    /// Gets the maximum number of files returned by the server.
    /// </summary>
    public int MaxResults { get; init; } = 500;

    /// <summary>
    /// Gets whether deleted, purged, or archived files are included.
    /// </summary>
    public bool IncludeDeleted { get; init; }

    /// <summary>
    /// Gets whether the server should ignore case while matching the filespec.
    /// </summary>
    public bool IgnoreCase { get; init; } = true;
}
