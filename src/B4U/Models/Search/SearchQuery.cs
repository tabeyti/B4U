using System;
using System.Collections.Generic;

namespace B4U.Models.Search;

/// <summary>
/// Immutable normalized Search tool query.
/// </summary>
public sealed record SearchQuery
{
    /// <summary>
    /// Gets the selected search mode.
    /// </summary>
    public SearchMode Mode { get; init; } = SearchMode.Changelists;

    /// <summary>
    /// Gets the selected search scope.
    /// </summary>
    public SearchScope Scope { get; init; } = SearchScope.CurrentSelection;

    /// <summary>
    /// Gets the explicit depot path when the scope requires one.
    /// </summary>
    public string? ExplicitPath { get; init; }

    /// <summary>
    /// Gets exact changelist IDs requested by the user.
    /// </summary>
    public IReadOnlyList<string> ChangeIds { get; init; } = [];

    /// <summary>
    /// Gets the beginning changelist range bound.
    /// </summary>
    public string? StartChange { get; init; }

    /// <summary>
    /// Gets the ending changelist range bound.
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
    /// Gets the user filter.
    /// </summary>
    public string? User { get; init; }

    /// <summary>
    /// Gets the client filter.
    /// </summary>
    public string? Client { get; init; }

    /// <summary>
    /// Gets the changelist status filter.
    /// </summary>
    public ChangeSearchStatus Status { get; init; } = ChangeSearchStatus.Submitted;

    /// <summary>
    /// Gets the client-side description substring filter.
    /// </summary>
    public string? DescriptionContains { get; init; }

    /// <summary>
    /// Gets the server-side substring filter applied to files in each candidate changelist.
    /// </summary>
    public string? ChangedFileContains { get; init; }

    /// <summary>
    /// Gets a path/name fragment to resolve within the selected scope.
    /// </summary>
    public string? PathFragment { get; init; }

    /// <summary>
    /// Gets whether integrated changelists should be included.
    /// </summary>
    public bool IncludeIntegratedChanges { get; init; }

    /// <summary>
    /// Gets whether file details should be loaded for result filtering or details.
    /// </summary>
    public bool IncludeFileDetails { get; init; }

    /// <summary>
    /// Gets the description mode requested from Perforce.
    /// </summary>
    public SearchDescriptionMode DescriptionMode { get; init; } = SearchDescriptionMode.Preview;

    /// <summary>
    /// Gets the maximum number of results to request.
    /// </summary>
    public int MaxResults { get; init; } = 500;
}
