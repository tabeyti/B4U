using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models.Search;

namespace B4U.Services.Base;

/// <summary>
/// Executes planned Search tool queries.
/// </summary>
public interface ISearchService
{
    /// <summary>
    /// Executes a planned changelist search.
    /// </summary>
    /// <param name="plan">The query plan to execute.</param>
    /// <param name="allowExpensive">Whether expensive plans are allowed.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Search results.</returns>
    Task<IReadOnlyList<ChangeSearchResult>> SearchChangesAsync(
        SearchQueryPlan plan,
        bool allowExpensive,
        CancellationToken cancellationToken = default);
}
