using System.Text.Json;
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
        var results = new List<UserRecord>();

        string? output = await svc.RunAsync("users").ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output)) return results;

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var rec = JsonSerializer.Deserialize<UserRecord>(line, svc.SerializerOptions);
                if (rec is null) continue;
                results.Add(rec);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing users records");
            return [];
        }

        return results;
    }
}
