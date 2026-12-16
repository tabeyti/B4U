using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Finds depot paths for reusable autocomplete controls.
/// </summary>
public interface IDepotPathSuggestionService
{
    /// <summary>
    /// Gets depot paths matching the partially entered path.
    /// </summary>
    Task<IReadOnlyList<string>> GetSuggestionsAsync(
        string path,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all immediate depot children at the entered location.
    /// </summary>
    Task<IReadOnlyList<string>> GetChildrenAsync(
        string path,
        CancellationToken cancellationToken = default);
}
