using B4U.Models.Search;

namespace B4U.Services.Base;

/// <summary>
/// Parses user search text into structured search query fields.
/// </summary>
public interface ISearchQueryParser
{
    /// <summary>
    /// Applies parsed tokens from the query text to a base query.
    /// </summary>
    /// <param name="baseQuery">The query built from explicit UI fields.</param>
    /// <param name="queryText">The user's free-form query text.</param>
    /// <returns>A normalized query with parsed tokens applied.</returns>
    SearchQuery Parse(SearchQuery baseQuery, string? queryText);
}
