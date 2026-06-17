using System.Threading;
using System.Threading.Tasks;
using B4U.Models.TimeLapse;

namespace B4U.Services.Base;

/// <summary>
/// Loads revision history and annotated revision content for the Time-lapse tool.
/// </summary>
public interface ITimeLapseService
{
    /// <summary>
    /// Loads bounded revision metadata for a depot file.
    /// </summary>
    Task<TimeLapseIndex> LoadIndexAsync(
        string depotFile,
        int maxRevisions,
        CancellationToken cancellationToken = default);

}
