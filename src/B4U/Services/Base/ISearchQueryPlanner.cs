using B4U.Models.Search;

namespace B4U.Services.Base;

/// <summary>
/// Normalizes and classifies search queries before execution.
/// </summary>
public interface ISearchQueryPlanner
{
    /// <summary>
    /// Creates an executable plan for the supplied query.
    /// </summary>
    /// <param name="query">The normalized query.</param>
    /// <returns>A classified query plan.</returns>
    SearchQueryPlan Plan(SearchQuery query);

    /// <summary>
    /// Creates an executable plan for a depot file search.
    /// </summary>
    /// <param name="query">The file query to normalize and bound.</param>
    /// <returns>A classified file search plan.</returns>
    FileSearchPlan PlanFiles(FileSearchQuery query);
}
