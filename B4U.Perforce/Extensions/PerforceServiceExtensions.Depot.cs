using System.Text.Json;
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
        var results = new List<DepotRecord>();

        string? output = await svc.RunAsync("depots").ConfigureAwait(false);
        if (string.IsNullOrEmpty(output)) return results;

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var rec = JsonSerializer.Deserialize<DepotRecord>(line, svc.SerializerOptions);
                if (rec is null) continue;
                results.Add(rec);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing depot records");
            return [];
        }

        return results;
    }

    public static async Task<IReadOnlyList<FStatRecord>> DirsAsync(this PerforceService svc, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DirsAsync));
        var results = new List<FStatRecord>();

        string? output = await svc.RunAsync("dirs", paths.Select(p => $"{p}/*").ToArray()).ConfigureAwait(false);
        if (null == output) return results;
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing dir records");
            return [];
        }
        return results;
    }
}
