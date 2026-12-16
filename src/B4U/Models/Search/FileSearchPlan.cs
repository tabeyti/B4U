using System.Collections.Generic;

namespace B4U.Models.Search;

/// <summary>
/// Normalized and bounded depot file search ready for execution.
/// </summary>
public sealed record FileSearchPlan
{
    /// <summary>
    /// Gets the normalized query.
    /// </summary>
    public FileSearchQuery Query { get; init; } = new();

    /// <summary>
    /// Gets the search cost classification.
    /// </summary>
    public SearchCost Cost { get; init; } = SearchCost.Blocked;

    /// <summary>
    /// Gets a concise explanation of the search scope.
    /// </summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>
    /// Gets validation or safety guidance.
    /// </summary>
    public IReadOnlyList<string> Guidance { get; init; } = [];

    /// <summary>
    /// Gets the planned Perforce command.
    /// </summary>
    public PlannedPerforceCommand? Command { get; init; }

    /// <summary>
    /// Gets whether the query cannot be executed yet.
    /// </summary>
    public bool IsBlocked => Cost == SearchCost.Blocked;
}
