using System.Text;
using System.Text.RegularExpressions;
using B4U.Core.Models;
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
        var results = new List<FStatRecord>();

        string clientPath = string.IsNullOrWhiteSpace(svc.Client) ? "//..." : $"//{svc.Client}/...";
        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Rcu", clientPath]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                FStatRecord? record = System.Text.Json.JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (record is null || string.IsNullOrWhiteSpace(record.DepotFile))
                {
                    continue;
                }

                results.Add(record);
            }
            catch (Exception ex)
            {
                svc.Logger.Debug(ex, "Skipping unresolved fstat line");
            }
        }

        return results;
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
        var results = new List<FStatRecord>();

        if (string.IsNullOrWhiteSpace(changeId))
        {
            return results;
        }

        string clientPath = string.IsNullOrWhiteSpace(svc.Client) ? "//..." : $"//{svc.Client}/...";
        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Rcu", "-e", changeId, clientPath]).ConfigureAwait(false);
        // TODO: Kind of hacky. Need better response mechanism
        if (string.IsNullOrWhiteSpace(output) || output.Contains("not opened in that changelist"))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                FStatRecord? record = System.Text.Json.JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (record is null || string.IsNullOrWhiteSpace(record.DepotFile))
                {
                    continue;
                }

                results.Add(record);
            }
            catch (Exception ex)
            {
                svc.Logger.Debug(ex, "Skipping unresolved fstat line for CL {ChangeId}", changeId);
            }
        }

        return results;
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
        var results = new List<FStatRecord>();

        if (string.IsNullOrWhiteSpace(changeId))
        {
            return results;
        }

        string clientPath = string.IsNullOrWhiteSpace(svc.Client) ? "//..." : $"//{svc.Client}/...";
        
        // Use -Rco to filter for files opened in this change (matches P4V behavior)
        // The response includes headRev/haveRev which we can use to detect out-of-date files
        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Rco", "-e", changeId, clientPath]).ConfigureAwait(false);
        // TODO: Kind of hacky. Need better response mechanism
        if (string.IsNullOrWhiteSpace(output) || output.Contains("not opened in that changelist"))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                FStatRecord? record = System.Text.Json.JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (record is null || string.IsNullOrWhiteSpace(record.DepotFile))
                {
                    continue;
                }

                results.Add(record);
            }
            catch (Exception ex)
            {
                svc.Logger.Debug(ex, "Skipping opened fstat line for CL {ChangeId}", changeId);
            }
        }

        return results;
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
        var results = new List<FStatRecord>();

        if (depotFiles == null || depotFiles.Count == 0)
        {
            return results;
        }

        var args = new List<string> { "-Olhp", "-Rcu" };
        args.AddRange(depotFiles.Where(path => !string.IsNullOrWhiteSpace(path)));

        string? output = await svc.RunAsync("fstat", args.ToArray()).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Contains("not opened on this client")) continue;

            try
            {
                FStatRecord? record = System.Text.Json.JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (record is null || string.IsNullOrWhiteSpace(record.DepotFile))
                {
                    continue;
                }

                results.Add(record);
            }
            catch (Exception ex)
            {
                svc.Logger.Debug(ex, "Skipping unresolved fstat line while resolving explicit files");
            }
        }

        return results;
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
        var results = new List<ResolveRecord>();

        if (files == null || files.Count == 0)
        {
            return results;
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
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                ResolveRecord? record = System.Text.Json.JsonSerializer.Deserialize<ResolveRecord>(line, svc.SerializerOptions);
                if (record != null && !string.IsNullOrWhiteSpace(record.FromFile))
                {
                    results.Add(record);
                }
            }
            catch (Exception ex)
            {
                svc.Logger.Debug(ex, "Skipping resolve record line");
            }
        }

        return results;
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

                ResolveRecord? record = null;
                string? diffChunkData = null;

                foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    try
                    {
                        // Try to parse as resolve record first
                        var parsed = System.Text.Json.JsonSerializer.Deserialize<ResolveRecord>(line, svc.SerializerOptions);
                        if (parsed != null && !string.IsNullOrWhiteSpace(parsed.FromFile))
                        {
                            record = parsed;
                        }
                        else
                        {
                            // Check if it's a diff chunk summary (has "data" field)
                            var dataRecord = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(line, svc.SerializerOptions);
                            if (dataRecord.TryGetProperty("data", out var dataValue))
                            {
                                diffChunkData = dataValue.GetString();
                            }
                        }
                    }
                    catch
                    {
                        // Ignore parse errors for individual lines
                    }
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
        foreach (string line in rawOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Contains(depotFile, StringComparison.OrdinalIgnoreCase))
            {
                builder.AppendLine(line.TrimEnd());
            }
        }

        return builder.ToString().TrimEnd();
    }
}
