using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Path mapping Perforce service extensions (where).
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Maps depot paths to local filesystem paths using "p4 where".
    /// </summary>
    /// <param name="svc">The Perforce service instance.</param>
    /// <param name="paths">One or more depot or local paths to map.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of WhereRecord containing depot, client, and local path mappings.</returns>
    public static async Task<IReadOnlyList<WhereRecord>> WhereAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(WhereAsync));
        if (paths == null || paths.Count == 0)
        {
            return [];
        }

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("where", paths.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<WhereRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(WhereAsync));
    }

    /// <summary>
    /// Maps a single depot path to local filesystem path using "p4 where".
    /// </summary>
    /// <param name="svc">The Perforce service instance.</param>
    /// <param name="path">A depot or local path to map.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>WhereRecord if mapping exists, null otherwise.</returns>
    public static async Task<WhereRecord?> WhereAsync(
        this PerforceService svc,
        string path,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<WhereRecord> results = await svc.WhereAsync([path], cancellationToken).ConfigureAwait(false);
        return results.FirstOrDefault();
    }
}
