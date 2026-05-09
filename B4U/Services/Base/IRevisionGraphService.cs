using System.Threading;
using System.Threading.Tasks;
using B4U.Models.RevisionGraph;

namespace B4U.Services.Base;

/// <summary>
/// Builds revision graph models from Perforce history data.
/// </summary>
public interface IRevisionGraphService
{
    /// <summary>
    /// Loads a revision graph for a depot file.
    /// </summary>
    Task<RevisionGraph> LoadAsync(RevisionGraphRequest request, CancellationToken cancellationToken = default);
}
