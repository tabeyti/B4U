using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Core.Models;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Resolve-related Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Gets all unresolved files in the current workspace.
    /// </summary>
    public static async Task<IReadOnlyList<FStatRecord>> GetAllUnresolvedFilesAsync(
        this PerforceService svc,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetAllUnresolvedFilesAsync));
        string clientPath = string.IsNullOrWhiteSpace(svc.Client) ? "//..." : $"//{svc.Client}/...";
        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Rcu", clientPath]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetAllUnresolvedFilesAsync),
            element => element.TryGetProperty("depotFile", out JsonElement _depotFile));
    }

    /// <summary>
    /// Gets unresolved files for a changelist using fstat unresolved filtering.
    /// </summary>
    public static async Task<IReadOnlyList<FStatRecord>> GetUnresolvedFilesInChangeAsync(
        this PerforceService svc,
        string changeId,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetUnresolvedFilesInChangeAsync));
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return [];
        }

        string clientPath = string.IsNullOrWhiteSpace(svc.Client) ? "//..." : $"//{svc.Client}/...";
        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Rcu", "-e", changeId, clientPath]).ConfigureAwait(false);
        // TODO: Kind of hacky. Need better response mechanism
        if (string.IsNullOrWhiteSpace(output) || output.Contains("not opened in that changelist"))
        {
            return [];
        }
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetUnresolvedFilesInChangeAsync),
            element => element.TryGetProperty("depotFile", out JsonElement _depotFile));
    }

    /// <summary>
    /// Gets opened files for a changelist using fstat with full metadata.
    /// This returns FStatRecords with headRev/haveRev for out-of-date detection.
    /// Uses -Rco filter (opened in change) like P4V does.
    /// </summary>
    public static async Task<IReadOnlyList<FStatRecord>> GetOpenedFilesInChangeAsync(
        this PerforceService svc,
        string changeId,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetOpenedFilesInChangeAsync));
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return [];
        }

        string clientPath = string.IsNullOrWhiteSpace(svc.Client) ? "//..." : $"//{svc.Client}/...";
        
        // Use -Rco to filter for files opened in this change (matches P4V behavior)
        // The response includes headRev/haveRev which we can use to detect out-of-date files
        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Rco", "-e", changeId, clientPath]).ConfigureAwait(false);
        // TODO: Kind of hacky. Need better response mechanism
        if (string.IsNullOrWhiteSpace(output) || output.Contains("not opened in that changelist"))
        {
            return [];
        }
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetOpenedFilesInChangeAsync),
            element => element.TryGetProperty("depotFile", out JsonElement _depotFile));
    }

    /// <summary>
    /// Gets unresolved file metadata for the specified depot files.
    /// </summary>
    public static async Task<IReadOnlyList<FStatRecord>> GetUnresolvedFilesAsync(
        this PerforceService svc,
        IReadOnlyList<string> depotFiles,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetUnresolvedFilesAsync));
        if (depotFiles == null || depotFiles.Count == 0)
        {
            return [];
        }

        var args = new List<string> { "-Olhp", "-Rcu" };
        args.AddRange(depotFiles.Where(path => !string.IsNullOrWhiteSpace(path)));

        string? output = await svc.RunAsync("fstat", args.ToArray()).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetUnresolvedFilesAsync),
            element => element.TryGetProperty("depotFile", out JsonElement _depotFile));
    }

    /// <summary>
    /// Gets resolve records for the specified files using JSON deserialization.
    /// </summary>
    public static async Task<IReadOnlyList<ResolveRecord>> GetResolveRecordsAsync(
        this PerforceService svc,
        IReadOnlyList<string> files,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetResolveRecordsAsync));
        if (files == null || files.Count == 0)
        {
            return [];
        }

        var args = new List<string> { "-n" };
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.AddRange(files.Where(path => !string.IsNullOrWhiteSpace(path)));
        string? output = await svc.RunAsync("resolve", args.ToArray()).ConfigureAwait(false);
        
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }
        return PerforceJsonRecordParser.ParseRecords<ResolveRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetResolveRecordsAsync),
            element => element.TryGetProperty("fromFile", out JsonElement _fromFile));
    }

    /// <summary>
    /// Gets detailed resolve records including diff chunk counts for the specified files.
    /// Uses <c>p4 resolve -n -o</c> to get resolve metadata and diff chunk summary.
    /// </summary>
    public static async Task<IReadOnlyList<ResolveRecord>> GetDetailedResolveRecordsAsync(
        this PerforceService svc,
        IReadOnlyList<string> files,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetDetailedResolveRecordsAsync));
        var results = new List<ResolveRecord>();

        if (files == null || files.Count == 0)
        {
            return results;
        }

        // Process files one at a time to get individual diff chunk summaries
        foreach (string file in files.Where(path => !string.IsNullOrWhiteSpace(path)))
        {
            try
            {
                var args = new List<string> { "-N", "-o" };
                if (!string.IsNullOrWhiteSpace(changeId))
                {
                    args.Add("-c");
                    args.Add(changeId);
                }
                args.Add(file);

                string? output = await svc.RunAsync("resolve", args.ToArray()).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(output))
                {
                    continue;
                }

                ResolveRecord? record = PerforceJsonRecordParser.ParseSingle<ResolveRecord>(
                    output,
                    svc.SerializerOptions,
                    svc.Logger,
                    nameof(GetDetailedResolveRecordsAsync),
                    element => element.TryGetProperty("fromFile", out JsonElement _fromFile));

                JsonElement? dataRecord = PerforceJsonRecordParser.ParseSingle<JsonElement>(
                    output,
                    svc.SerializerOptions,
                    svc.Logger,
                    nameof(GetDetailedResolveRecordsAsync),
                    element => element.TryGetProperty("data", out JsonElement _data));
                string? diffChunkData = null;
                if (dataRecord is JsonElement dataElement && dataElement.TryGetProperty("data", out JsonElement dataValue))
                {
                    diffChunkData = dataValue.GetString();
                }

                if (record != null)
                {
                    if (!string.IsNullOrWhiteSpace(diffChunkData))
                    {
                        record.ParseDiffChunkSummary(diffChunkData);
                    }
                    results.Add(record);
                }
            }
            catch (Exception ex)
            {
                svc.Logger.Debug(ex, "Failed to get detailed resolve record for {File}", file);
            }
        }

        return results;
    }

    /// <summary>
    /// Applies the provided resolve action to one or more depot files.
    /// </summary>
    public static async Task<string> ResolveAsync(
        this PerforceService svc,
        ResolveAction action,
        IReadOnlyList<string> depotFiles,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ResolveAsync));

        if (depotFiles == null || depotFiles.Count == 0)
        {
            return string.Empty;
        }

        var args = new List<string> { ResolveActionToFlag(action) };
        if (!string.IsNullOrWhiteSpace(changeId) && !string.Equals(changeId, "default", StringComparison.OrdinalIgnoreCase))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.AddRange(depotFiles.Where(path => !string.IsNullOrWhiteSpace(path)));
        return await svc.RunRawAsync("resolve", args.ToArray()).ConfigureAwait(false) ?? string.Empty;
    }


    /// <summary>
    /// Converts a resolve action into the corresponding CLI flag.
    /// </summary>
    /// <remarks>
    /// Note: "Accept Edit" (ae) is not included because it's only valid within
    /// an interactive resolve session, not as a command-line flag.
    /// </remarks>
    public static string ResolveActionToFlag(ResolveAction action)
    {
        return action switch
        {
            ResolveAction.Safe => "-as",
            ResolveAction.Auto => "-am",
            ResolveAction.ForceMerge => "-af",
            ResolveAction.AcceptYours => "-ay",
            ResolveAction.AcceptTheirs => "-at",
            _ => "-as"
        };
    }

    /// <summary>
    /// Filters raw preview output for a single depot file.
    /// </summary>
    public static string FilterResolvePreviewForDepotFile(string rawOutput, string depotFile)
    {
        if (string.IsNullOrWhiteSpace(rawOutput) || string.IsNullOrWhiteSpace(depotFile))
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (string line in PerforceJsonRecordParser.EnumerateNonEmptyLines(rawOutput))
        {
            if (line.Contains(depotFile, StringComparison.OrdinalIgnoreCase))
            {
                builder.AppendLine(line.TrimEnd());
            }
        }

        return builder.ToString().TrimEnd();
    }
}
