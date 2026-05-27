using B4U.Perforce.Records;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Application service for stream browsing and stream spec operations.
/// </summary>
public interface IStreamService
{
    Task<IReadOnlyList<StreamRecord>> GetStreamsAsync(StreamQuery query, CancellationToken cancellationToken = default);
    Task<StreamSpecRecord?> GetStreamSpecAsync(string stream, CancellationToken cancellationToken = default);
}
