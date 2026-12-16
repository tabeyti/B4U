using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Resolves depot and local paths using the active Perforce workspace mapping.
/// </summary>
public interface IPathResolutionService
{
    /// <summary>
    /// Resolves local filesystem paths for the provided depot paths.
    /// </summary>
    Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotPaths);

    /// <summary>
    /// Resolves depot paths for the provided local filesystem paths.
    /// </summary>
    Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths);
}
