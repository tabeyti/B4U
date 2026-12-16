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
    Task<SpecSaveResult> SaveStreamSpecAsync(StreamSpecRecord spec, bool force = false, CancellationToken cancellationToken = default);
    Task<StreamCommandResult> CheckOutCurrentStreamSpecAsync(string? changeId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OpenedStreamSpecRecord>> GetOpenedStreamSpecsAsync(string? changeId = null, CancellationToken cancellationToken = default);
    Task<IstatRecord?> GetIntegrationStatusAsync(string stream, StreamGraphHintScope scope, CancellationToken cancellationToken = default);
    Task<string?> SwitchStreamAsync(StreamSwitchRequest request, CancellationToken cancellationToken = default);
}
