using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// User-related Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<UserRecord>> UsersAsync(this PerforceService svc, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(UsersAsync));
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("users").ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<UserRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(UsersAsync));
    }
}
