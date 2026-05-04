using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Depot and directory Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<DepotRecord>> DepotsAsync(this PerforceService svc, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DepotsAsync));
        string? output = await svc.RunAsync("depots").ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<DepotRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(DepotsAsync));
    }

    public static async Task<IReadOnlyList<FStatRecord>> DirsAsync(this PerforceService svc, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DirsAsync));
        string? output = await svc.RunAsync("dirs", paths.Select(p => $"{p}/*").ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(DirsAsync));
    }
}
