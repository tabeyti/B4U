using System;

namespace B4U.Models.Search;

/// <summary>
/// Immutable query for locating depot files by name or partial path.
/// </summary>
public sealed record FileSearchQuery
{
    /// <summary>
    /// Gets the file name or partial path supplied by the user.
    /// </summary>
    public string SearchText { get; init; } = string.Empty;

    /// <summary>
    /// Gets the selected depot scope.
    /// </summary>
    public SearchScope Scope { get; init; } = SearchScope.EntireDepot;

    /// <summary>
    /// Gets the resolved depot path used for current or explicit scope.
    /// </summary>
    public string? ExplicitPath { get; init; }

    /// <summary>
    /// Gets the file-name matching behavior.
    /// </summary>
    public FileNameMatchMode MatchMode { get; init; } = FileNameMatchMode.Contains;

    /// <summary>
    /// Gets the optional beginning changelist bound.
    /// </summary>
    public string? StartChange { get; init; }

    /// <summary>
    /// Gets the optional ending changelist bound.
    /// </summary>
    public string? EndChange { get; init; }

    /// <summary>
    /// Gets the optional beginning date bound.
    /// </summary>
    public DateTimeOffset? StartDate { get; init; }

    /// <summary>
    /// Gets the optional ending date bound.
    /// </summary>
    public DateTimeOffset? EndDate { get; init; }

    /// <summary>
    /// Gets whether deleted, purged, or archived files are included.
    /// </summary>
    public bool IncludeDeleted { get; init; }

    /// <summary>
    /// Gets whether file matching ignores case on a case-sensitive server.
    /// </summary>
    public bool IgnoreCase { get; init; } = true;

    /// <summary>
    /// Gets the maximum number of files to return.
    /// </summary>
    public int MaxResults { get; init; } = 500;
}
