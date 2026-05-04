using System.Collections.Generic;

namespace B4U.Models.Search;

/// <summary>
/// Planned and classified search query ready for execution.
/// </summary>
public sealed record SearchQueryPlan
{
    /// <summary>
    /// Gets the normalized query.
    /// </summary>
    public SearchQuery Query { get; init; } = new();

    /// <summary>
    /// Gets the cost classification.
    /// </summary>
    public SearchCost Cost { get; init; } = SearchCost.Blocked;

    /// <summary>
    /// Gets a short human-readable plan summary.
    /// </summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>
    /// Gets reasons that explain the cost classification.
    /// </summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>
    /// Gets suggestions for narrowing or improving the query.
    /// </summary>
    public IReadOnlyList<string> Suggestions { get; init; } = [];

    /// <summary>
    /// Gets the planned Perforce commands.
    /// </summary>
    public IReadOnlyList<PlannedPerforceCommand> Commands { get; init; } = [];

    /// <summary>
    /// Gets whether the query is blocked.
    /// </summary>
    public bool IsBlocked => Cost == SearchCost.Blocked;

    /// <summary>
    /// Gets whether the query should require explicit confirmation.
    /// </summary>
    public bool RequiresConfirmation => Cost is SearchCost.Expensive or SearchCost.Blocked;
}
