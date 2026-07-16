using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Services.Base;

namespace B4U.Services.Workflows;

/// <summary>
/// Resolves depot and local paths through Perforce workspace mapping.
/// </summary>
public sealed class PathResolutionService : IPathResolutionService
{
    private readonly PerforceService _perforceService;

    /// <summary>
    /// Initializes a new instance of the <see cref="PathResolutionService"/> class.
    /// </summary>
    public PathResolutionService(PerforceService perforceService)
    {
        _perforceService = perforceService;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotPaths)
    {
        if (depotPaths.Count == 0)
        {
            return [];
        }

        var whereRecords = await _perforceService.WhereAsync(depotPaths);
        return whereRecords
            .Where(record => !record.Unmap && !string.IsNullOrWhiteSpace(record.Path))
            .Select(record => record.Path)
            .Distinct(System.StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths)
    {
        if (localPaths.Count == 0)
        {
            return [];
        }

        var whereRecords = await _perforceService.WhereAsync(localPaths);
        return whereRecords
            .Where(record => !record.Unmap && !string.IsNullOrWhiteSpace(record.DepotFile))
            .Select(record => record.DepotFile)
            .ToList();
    }
}
