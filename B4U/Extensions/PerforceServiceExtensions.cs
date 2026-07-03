using B4U.Perforce;
using B4U.Perforce.Records;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Extensions;

/// <summary>
/// Batched status info for a pending changelist.
/// Note: HasShelved is now determined from p4 changes output (Shelved/IsPromoted fields)
/// and is set in PendingChangeViewModel constructor, so it's not included here.
/// </summary>
public class PendingChangeStatusInfo
{
    public string ChangeId { get; set; } = string.Empty;
    public bool HasOpened { get; set; }
    public bool HasUnresolved { get; set; }
}

public static class PerforceServiceExtensions
{
    private const int StatusProbeConcurrency = 4;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    /// <summary>
    /// Gets the client-scoped file path for fstat queries.
    /// Using client path (//clientname/...) is much faster than depot-wide (//...).
    /// </summary>
    private static string GetClientPath(PerforceService perforceService)
    {
        return string.IsNullOrEmpty(perforceService.Client) 
            ? "//..." 
            : $"//{perforceService.Client}/...";
    }

    /// <summary>
    /// Gets status info (opened, unresolved) for multiple changelists in batched P4 calls.
    /// Uses client-scoped probes for opened status because p4 opened -So can return no rows
    /// when the current workspace does not have a stream mapping.
    /// Note: HasShelved is now determined from p4 changes output (Shelved/IsPromoted fields).
    /// </summary>
    public static async Task<Dictionary<string, PendingChangeStatusInfo>> GetPendingChangeStatusBatchAsync(
        this PerforceService perforceService,
        IReadOnlyList<string> changeIds,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, PendingChangeStatusInfo>(StringComparer.OrdinalIgnoreCase);
        
        // Initialize all change IDs
        foreach (var changeId in changeIds)
        {
            result[changeId] = new PendingChangeStatusInfo { ChangeId = changeId };
        }

        if (changeIds.Count == 0)
            return result;

        // P4V uses per-changelist fstat probes for this status. The -m1 flag keeps each
        // command bounded because we only need to know whether at least one opened file exists.
        var openedTask = GetOpenedChangeIdsAsync(perforceService, changeIds, cancellationToken);
        
        // 2. Get unresolved info using batched fstat
        var unresolvedTask = GetUnresolvedChangeIdsAsync(perforceService, changeIds, cancellationToken);

        await Task.WhenAll(openedTask, unresolvedTask).ConfigureAwait(false);

        var openedChangeIds = openedTask.Result;
        var unresolvedChangeIds = unresolvedTask.Result;

        // Update results
        foreach (var changeId in changeIds)
        {
            if (result.TryGetValue(changeId, out var info))
            {
                info.HasOpened = openedChangeIds.Contains(changeId);
                info.HasUnresolved = unresolvedChangeIds.Contains(changeId);
            }
        }

        return result;
    }

    /// <summary>
    /// Gets all change IDs that have opened files using bounded client-scoped fstat probes.
    /// </summary>
    private static async Task<HashSet<string>> GetOpenedChangeIdsAsync(
        PerforceService perforceService,
        IReadOnlyList<string> changeIds,
        CancellationToken cancellationToken)
    {
        var openedChangeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] distinctChangeIds = changeIds
            .Where(changeId => !string.IsNullOrWhiteSpace(changeId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (distinctChangeIds.Length == 0)
        {
            return openedChangeIds;
        }

        using var gate = new SemaphoreSlim(StatusProbeConcurrency);
        var tasks = new List<Task<(string ChangeId, bool HasOpened)>>(distinctChangeIds.Length);

        foreach (string changeId in distinctChangeIds)
        {
            tasks.Add(GetOpenedStatusAsync(perforceService, changeId, gate, cancellationToken));
        }

        (string ChangeId, bool HasOpened)[] results = await Task.WhenAll(tasks).ConfigureAwait(false);
        foreach ((string changeId, bool hasOpened) in results)
        {
            if (hasOpened)
            {
                openedChangeIds.Add(changeId);
            }
        }

        return openedChangeIds;
    }

    private static async Task<(string ChangeId, bool HasOpened)> GetOpenedStatusAsync(
        PerforceService perforceService,
        string changeId,
        SemaphoreSlim gate,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool hasOpened = await perforceService.HasOpened(changeId, cancellationToken).ConfigureAwait(false);
            return (changeId, hasOpened);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Gets all change IDs that have unresolved files using batched fstat.
    /// </summary>
    private static async Task<HashSet<string>> GetUnresolvedChangeIdsAsync(
        PerforceService perforceService,
        IReadOnlyList<string> changeIds,
        CancellationToken cancellationToken)
    {
        try
        {
            string clientPath = GetClientPath(perforceService);
            
            // Use fstat with -Rcu (unresolved) for all files, then filter by change
            // This is more efficient than individual calls per CL
            IReadOnlyList<JsonElement> records = await perforceService.RunRecordsAsync("fstat", ["-Olhp", "-Rcu", clientPath]).ConfigureAwait(false);
            var targetChangeIds = new HashSet<string>(changeIds, StringComparer.OrdinalIgnoreCase);
            return ParseUnresolvedChangeIdsFromRecords(records, targetChangeIds);
        }
        catch (Exception) { /* Return empty set on error */ }

        return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    internal static HashSet<string> ParseUnresolvedChangeIdsFromOutput(
        string? output,
        IReadOnlySet<string> targetChangeIds)
    {
        var unresolvedChangeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(output))
        {
            return unresolvedChangeIds;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                FStatRecord? record = JsonSerializer.Deserialize<FStatRecord>(line, JsonOptions);
                if (record != null && !string.IsNullOrEmpty(record.Change) && targetChangeIds.Contains(record.Change))
                {
                    unresolvedChangeIds.Add(record.Change);
                }
            }
            catch
            {
                // Skip malformed lines.
            }
        }

        return unresolvedChangeIds;
    }

    internal static HashSet<string> ParseUnresolvedChangeIdsFromRecords(
        IReadOnlyList<JsonElement> records,
        IReadOnlySet<string> targetChangeIds)
    {
        var unresolvedChangeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (JsonElement record in records)
        {
            try
            {
                FStatRecord? fstatRecord = record.Deserialize<FStatRecord>(JsonOptions);
                if (fstatRecord != null && !string.IsNullOrEmpty(fstatRecord.Change) && targetChangeIds.Contains(fstatRecord.Change))
                {
                    unresolvedChangeIds.Add(fstatRecord.Change);
                }
            }
            catch
            {
                // Skip malformed records.
            }
        }

        return unresolvedChangeIds;
    }

    private static bool IsDefaultChangeId(string changeId)
    {
        return string.Equals(changeId, "default", StringComparison.OrdinalIgnoreCase)
            || string.Equals(changeId, "0", StringComparison.Ordinal);
    }

    /// <summary>
    /// Checks if the changelist has files that need resolve.
    /// </summary>
    public static async Task<bool> HasUnresolved(this PerforceService perforceService, string cl, CancellationToken cancellationToken = default)
    {
        try
        {
            // -Rcu filters for files that need resolve (unresolved) - matches P4V behavior
            // -m1 limits to 1 result (we only need to know if any exist)
            // -e cl filters to the specific changelist
            // Use client path for performance (P4V does this)
            string clientPath = GetClientPath(perforceService);
            IReadOnlyList<JsonElement> records = await perforceService.RunRecordsAsync("fstat", ["-m1", "-Olhp", "-Rcu", "-e", cl, clientPath]).ConfigureAwait(false);
            return records.Any(static record => record.ValueKind == JsonValueKind.Object && record.TryGetProperty("depotFile", out JsonElement _));
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks if the changelist has opened files.
    /// </summary>
    public static async Task<bool> HasOpened(this PerforceService perforceService, string cl, CancellationToken cancellationToken = default)
    {
        try
        {
            // -Rco filters for files that are opened - matches P4V behavior
            string clientPath = GetClientPath(perforceService);
            IReadOnlyList<JsonElement> records = await perforceService.RunRecordsAsync("fstat", ["-m1", "-Olhp", "-Rco", "-e", cl, clientPath]).ConfigureAwait(false);
            return records.Any(static record => record.ValueKind == JsonValueKind.Object && record.TryGetProperty("depotFile", out JsonElement _));
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks if the changelist has shelved files.
    /// </summary>
    public static async Task<bool> HasShelved(this PerforceService perforceService, string cl, CancellationToken cancellationToken = default)
    {
        try
        {
            // -Rcs filters for files that are shelved
            string clientPath = GetClientPath(perforceService);
            IReadOnlyList<JsonElement> records = await perforceService.RunRecordsAsync("fstat", ["-m1", "-Olhp", "-Rcs", "-e", cl, clientPath]).ConfigureAwait(false);
            return records.Any(static record => record.ValueKind == JsonValueKind.Object && record.TryGetProperty("depotFile", out JsonElement _));
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks if the changelist has files that are out of date (head revision is newer than have revision).
    /// </summary>
    public static async Task<bool> HasOutOfDate(this PerforceService perforceService, string cl, CancellationToken cancellationToken = default)
    {
        try
        {
            // -Rh filters for files where headRev > haveRev (out of date)
            string clientPath = GetClientPath(perforceService);
            IReadOnlyList<JsonElement> records = await perforceService.RunRecordsAsync("fstat", ["-m1", "-Olhp", "-Rh", "-e", cl, clientPath]).ConfigureAwait(false);
            return records.Any(static record => record.ValueKind == JsonValueKind.Object && record.TryGetProperty("depotFile", out JsonElement _));
        }
        catch (Exception)
        {
            return false;
        }
    }
}
