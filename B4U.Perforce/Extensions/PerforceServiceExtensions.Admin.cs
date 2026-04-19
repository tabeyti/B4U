using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Admin and seeding oriented Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    private const int ReconcileProgressTypeFiles = 3;
    private const int ReconcileProgressTypeItems = 5;
    private const int ReconcileProgressTypeDirs = 6;

    private const int ReconcileProgressUnitsFiles = 2;
    private const int ReconcileProgressUnitsItems = 6;
    private const int ReconcileProgressUnitsDirs = 7;

    internal sealed class ReconcilePreviewProgressState
    {
        public ReconcilePreviewPhase Phase { get; set; } = ReconcilePreviewPhase.Scanning;
        public int ItemsTotal { get; set; }
        public int ItemsCompleted { get; set; }
        public string? Description { get; set; }
    }

    public static async Task<IReadOnlyList<StreamRecord>> StreamsAsync(this PerforceService svc, string pathSpec, bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        var results = new List<StreamRecord>();

        if (string.IsNullOrWhiteSpace(pathSpec))
        {
            return results;
        }

        var args = new List<string>();
        if (includeDeleted)
        {
            args.Add("-a");
        }

        args.Add(pathSpec);

        string? output = await svc.RunAsync("streams", args.ToArray()).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output) || output.Contains("no such stream"))
        {
            return results;
        }

        try
        {
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                StreamRecord? record = JsonSerializer.Deserialize<StreamRecord>(line, svc.SerializerOptions);
                if (record is null)
                {
                    continue;
                }

                results.Add(record);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing stream records");
            return [];
        }

        return results;
    }

    public static async Task<DepotSpecRecord?> GetDepotSpecAsync(this PerforceService svc, string depotName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(depotName))
        {
            return null;
        }

        string? raw = await svc.RunRawAsync("depot", ["-o", depotName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return new DepotSpecRecord
        {
            Depot = PerforceFormUtilities.ReadSingleField(raw, "Depot"),
            Owner = PerforceFormUtilities.ReadSingleField(raw, "Owner"),
            Description = PerforceFormUtilities.ReadMultilineField(raw, "Description"),
            Type = PerforceFormUtilities.ReadSingleField(raw, "Type"),
            Map = PerforceFormUtilities.ReadSingleField(raw, "Map"),
            StreamDepth = PerforceFormUtilities.ReadSingleField(raw, "StreamDepth")
        };
    }

    public static async Task<SpecSaveResult> SaveDepotSpecAsync(this PerforceService svc, DepotSpecRecord spec, CancellationToken cancellationToken = default)
    {
        var result = new SpecSaveResult();
        if (string.IsNullOrWhiteSpace(spec.Depot))
        {
            result.Message = "Depot name is required.";
            return result;
        }

        string? template = await svc.RunRawAsync("depot", ["-o", spec.Depot]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load depot template for '{spec.Depot}'.";
            return result;
        }

        string updatedSpec = template;
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Depot", spec.Depot);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Owner", spec.Owner);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Type", spec.Type);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Map", spec.Map);
        if (!string.IsNullOrWhiteSpace(spec.StreamDepth))
        {
            updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "StreamDepth", spec.StreamDepth);
        }

        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Description", spec.Description);
        return await SaveSpecAsync(svc, "depot", updatedSpec).ConfigureAwait(false);
    }

    public static async Task<StreamSpecRecord?> GetStreamSpecAsync(this PerforceService svc, string streamName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(streamName))
        {
            return null;
        }

        string? raw = await svc.RunRawAsync("stream", ["-o", streamName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return new StreamSpecRecord
        {
            Stream = PerforceFormUtilities.ReadSingleField(raw, "Stream"),
            Owner = PerforceFormUtilities.ReadSingleField(raw, "Owner"),
            Name = PerforceFormUtilities.ReadSingleField(raw, "Name"),
            Parent = PerforceFormUtilities.ReadSingleField(raw, "Parent"),
            Type = PerforceFormUtilities.ReadSingleField(raw, "Type"),
            Description = PerforceFormUtilities.ReadMultilineField(raw, "Description"),
            Options = PerforceFormUtilities.ReadSingleField(raw, "Options"),
            PathsText = PerforceFormUtilities.ReadMultilineField(raw, "Paths"),
            RemappedText = PerforceFormUtilities.ReadMultilineField(raw, "Remapped"),
            IgnoredText = PerforceFormUtilities.ReadMultilineField(raw, "Ignored")
        };
    }

    public static async Task<SpecSaveResult> SaveStreamSpecAsync(this PerforceService svc, StreamSpecRecord spec, CancellationToken cancellationToken = default)
    {
        var result = new SpecSaveResult();
        if (string.IsNullOrWhiteSpace(spec.Stream))
        {
            result.Message = "Stream name is required.";
            return result;
        }

        string? template = await svc.RunRawAsync("stream", ["-o", spec.Stream]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load stream template for '{spec.Stream}'.";
            return result;
        }

        string updatedSpec = template;
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Stream", spec.Stream);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Owner", spec.Owner);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Name", spec.Name);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Parent", spec.Parent);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Type", spec.Type);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Options", spec.Options);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Description", spec.Description);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Paths", spec.PathsText);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Remapped", spec.RemappedText);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Ignored", spec.IgnoredText);
        return await SaveSpecAsync(svc, "stream", updatedSpec).ConfigureAwait(false);
    }

    public static async Task<UserSpecRecord?> GetUserSpecAsync(this PerforceService svc, string userName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return null;
        }

        string? raw = await svc.RunRawAsync("user", ["-o", userName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return new UserSpecRecord
        {
            User = PerforceFormUtilities.ReadSingleField(raw, "User"),
            Email = PerforceFormUtilities.ReadSingleField(raw, "Email"),
            FullName = PerforceFormUtilities.ReadSingleField(raw, "FullName"),
            Type = PerforceFormUtilities.ReadSingleField(raw, "Type"),
            AuthMethod = PerforceFormUtilities.ReadSingleField(raw, "AuthMethod")
        };
    }

    public static async Task<SpecSaveResult> SaveUserSpecAsync(this PerforceService svc, UserSpecRecord spec, CancellationToken cancellationToken = default)
    {
        var result = new SpecSaveResult();
        if (string.IsNullOrWhiteSpace(spec.User))
        {
            result.Message = "User name is required.";
            return result;
        }

        string? template = await svc.RunRawAsync("user", ["-o", spec.User]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load user template for '{spec.User}'.";
            return result;
        }

        string updatedSpec = template;
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "User", spec.User);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Email", spec.Email);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "FullName", spec.FullName);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Type", spec.Type);
        if (!string.IsNullOrWhiteSpace(spec.AuthMethod))
        {
            updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "AuthMethod", spec.AuthMethod);
        }

        return await SaveSpecAsync(svc, "user", updatedSpec).ConfigureAwait(false);
    }

    public static Task<string?> SyncAsync(this PerforceService svc, string pathSpec, bool force = false, CancellationToken cancellationToken = default)
    {
        var args = new List<string>();
        if (force)
        {
            args.Add("-f");
        }

        args.Add(pathSpec);
        return svc.RunRawAsync("sync", args.ToArray());
    }

    public static Task<string?> ReconcileAsync(this PerforceService svc, string pathSpec, string? changeId = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-ead", "-M", "-f" };
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.Add(pathSpec);
        return svc.RunRawAsync("reconcile", args.ToArray());
    }

    /// <summary>
    /// Runs <c>p4 status</c> to preview reconcile results for the provided workspace paths.
    /// </summary>
    public static async Task<IReadOnlyList<ReconcilePreviewRecord>> StatusPreviewAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        bool includeEdits = true,
        bool includeAdds = true,
        bool includeDeletes = true,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(StatusPreviewAsync));
        var results = new List<ReconcilePreviewRecord>();

        string[] args = BuildReconcileArguments(
            previewOnly: true,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId: null,
            parallelism);

        string? output = await svc.RunAsync("status", args).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        return ParseStatusPreviewOutput(output, svc.SerializerOptions, svc.Logger);
    }

    /// <summary>
    /// Runs <c>p4 status</c> with native progress callbacks and updates the provided accumulator.
    /// </summary>
    public static async Task<IReadOnlyList<ReconcilePreviewRecord>> StatusPreviewWithAccumulatorAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        ReconcilePreviewProgressAccumulator accumulator,
        bool includeEdits = true,
        bool includeAdds = true,
        bool includeDeletes = true,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(StatusPreviewWithAccumulatorAsync));

        if (localPaths == null || localPaths.Count == 0)
        {
            accumulator.MarkCompleted();
            return [];
        }

        accumulator.Update(
            ReconcilePreviewPhase.Scanning,
            itemsTotal: 0,
            itemsCompleted: 0,
            description: "Reconciling workspace...");

        string[] args = BuildReconcileArguments(
            previewOnly: true,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId: null,
            parallelism);

        string? output;
        if (!string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client))
        {
            var progressState = new ReconcilePreviewProgressState();
            Action<PerforceProgressUpdate> directCallback = update =>
            {
                UpdateReconcileAccumulatorFromNative(update, progressState, accumulator);
            };

            output = await svc
                .RunNativeWithProgressCallbackAsync("status", args, directCallback, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            output = await svc.RunAsync("status", args).ConfigureAwait(false);
        }

        accumulator.MarkCompleted();
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        return ParseStatusPreviewOutput(output, svc.SerializerOptions, svc.Logger);
    }

    /// <summary>
    /// Applies reconcile to the provided workspace paths using the requested action categories.
    /// </summary>
    public static Task<string?> ReconcileAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        bool includeEdits,
        bool includeAdds,
        bool includeDeletes,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        string? changeId = null,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        string[] args = BuildReconcileArguments(
            previewOnly: false,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId,
            parallelism);

        return svc.RunRawAsync("reconcile", args);
    }

    /// <summary>
    /// Applies reconcile while updating the provided accumulator from native progress callbacks when available.
    /// </summary>
    public static async Task<string?> ReconcileWithAccumulatorAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        ReconcilePreviewProgressAccumulator accumulator,
        bool includeEdits,
        bool includeAdds,
        bool includeDeletes,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        string? changeId = null,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ReconcileWithAccumulatorAsync));

        if (localPaths == null || localPaths.Count == 0)
        {
            accumulator.MarkCompleted();
            return null;
        }

        accumulator.Update(
            ReconcilePreviewPhase.Reconciling,
            itemsTotal: 0,
            itemsCompleted: 0,
            description: "Applying reconcile changes...");

        string[] args = BuildReconcileArguments(
            previewOnly: false,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId,
            parallelism);

        string? output;
        if (!string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client))
        {
            var progressState = new ReconcilePreviewProgressState
            {
                Phase = ReconcilePreviewPhase.Reconciling
            };

            Action<PerforceProgressUpdate> directCallback = update =>
            {
                UpdateReconcileAccumulatorFromNative(update, progressState, accumulator);
            };

            output = await svc
                .RunNativeWithProgressCallbackAsync("reconcile", args, directCallback, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            output = await svc.RunRawAsync("reconcile", args).ConfigureAwait(false);
        }

        accumulator.MarkCompleted();
        return output;
    }

    public static Task<string?> IntegrateAsync(this PerforceService svc, string fromPath, string toPath, string? changeId = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.Add(fromPath);
        args.Add(toPath);
        return svc.RunRawAsync("integrate", args.ToArray());
    }

    public static Task<string?> PopulateStreamAsync(this PerforceService svc, string stream, string description, bool reverse = false, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-d", description, "-S", stream };
        if (reverse)
        {
            args.Add("-r");
        }

        return svc.RunCliTextAsync("populate", args.ToArray());
    }

    public static Task<string?> MergeFromStreamAsync(this PerforceService svc, string fromStream, string targetPath, string? changeId = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.Add("--from");
        args.Add(fromStream);
        args.Add(targetPath);
        return svc.RunRawAsync("merge", args.ToArray());
    }

    public static Task<string?> MoveAsync(this PerforceService svc, string sourcePath, string targetPath, string? changeId = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.Add(sourcePath);
        args.Add(targetPath);
        return svc.RunRawAsync("move", args.ToArray());
    }

    public static Task<string?> DeleteAsync(this PerforceService svc, IReadOnlyList<string> paths, string? changeId = null, CancellationToken cancellationToken = default)
    {
        if (paths == null || paths.Count == 0)
        {
            return Task.FromResult<string?>(string.Empty);
        }

        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.AddRange(paths);
        return svc.RunRawAsync("delete", args.ToArray());
    }

    public static Task<string?> SubmitAsync(this PerforceService svc, string changeId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return Task.FromResult<string?>(null);
        }

        return SubmitRawAsync(svc, changeId, cancellationToken);
    }

    private static async Task<string?> SubmitRawAsync(PerforceService svc, string changeId, CancellationToken cancellationToken)
    {
        var accumulator = new Models.SubmitProgressAccumulator();
        Models.SubmitResult result = await svc.SubmitWithAccumulatorAsync(changeId, accumulator, cancellationToken).ConfigureAwait(false);
        return result.RawOutput;
    }

    public static async Task<string?> CreatePendingChangeForAsync(this PerforceService svc, string user, string client, string description, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(CreatePendingChangeForAsync));

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(client))
        {
            return null;
        }

        string normalizedDescription = (description ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] descriptionLines = normalizedDescription.Split('\n');
        var specBuilder = new StringBuilder();
        specBuilder.AppendLine("Change: new");
        specBuilder.AppendLine($"Client: {client}");
        specBuilder.AppendLine($"User: {user}");
        specBuilder.AppendLine("Status: new");
        specBuilder.AppendLine("Description:");
        foreach (string descLine in descriptionLines)
        {
            specBuilder.AppendLine($"\t{descLine.TrimEnd('\r')}");
        }

        specBuilder.AppendLine();
        specBuilder.AppendLine("Files:");
        specBuilder.AppendLine();

        IReadOnlyList<JsonElement> result = await svc.RunWithInputAsync("change", ["-i"], () => specBuilder.ToString()).ConfigureAwait(false);
        foreach (JsonElement element in result)
        {
            if (element.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            string? message = element.GetString();
            if (string.IsNullOrWhiteSpace(message))
            {
                continue;
            }

            Match match = Regex.Match(message, @"Change\s+(\d+)\s+created", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        return null;
    }

    public static async Task<bool> UpdateSubmittedChangeMetadataAsync(this PerforceService svc, string changeId, string user, string client, DateTimeOffset submittedAtUtc, string? description = null, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(UpdateSubmittedChangeMetadataAsync));

        if (string.IsNullOrWhiteSpace(changeId))
        {
            return false;
        }

        string? existing = await svc.RunRawAsync("change", ["-o", changeId]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(existing))
        {
            return false;
        }

        string updated = PerforceFormUtilities.UpdateSubmittedChangeForm(existing, user, client, submittedAtUtc, description);
        IReadOnlyList<JsonElement> response = await svc.RunWithInputAsync("change", ["-f", "-i"], () => updated).ConfigureAwait(false);
        return response.Count > 0;
    }

    public static async Task<bool> DeleteWorkspaceAsync(this PerforceService svc, string workspaceName, CancellationToken cancellationToken = default)
    {
        await svc.RunRawAsync("client", ["-f", "-d", workspaceName]).ConfigureAwait(false);
        return true;
    }

    public static async Task<bool> DeleteUserAsync(this PerforceService svc, string userName, CancellationToken cancellationToken = default)
    {
        await svc.RunRawAsync("user", ["-f", "-d", userName]).ConfigureAwait(false);
        return true;
    }

    public static async Task<bool> DeleteStreamAsync(this PerforceService svc, string streamName, CancellationToken cancellationToken = default)
    {
        await svc.RunRawAsync("stream", ["-f", "-d", streamName]).ConfigureAwait(false);
        return true;
    }

    public static async Task<bool> ObliterateStreamAsync(this PerforceService svc, string streamName, CancellationToken cancellationToken = default)
    {
        await svc.RunRawAsync("stream", ["-f", "-y", "--obliterate", streamName]).ConfigureAwait(false);
        return true;
    }

    public static async Task<bool> DeleteDepotAsync(this PerforceService svc, string depotName, bool force = false, CancellationToken cancellationToken = default)
    {
        List<string> args = force ? ["-d", "-f", depotName] : ["-d", depotName];
        await svc.RunRawAsync("depot", args.ToArray()).ConfigureAwait(false);
        return true;
    }

    public static async Task<bool> ObliterateAsync(this PerforceService svc, string pathSpec, CancellationToken cancellationToken = default)
    {
        await svc.RunRawAsync("obliterate", ["-y", pathSpec]).ConfigureAwait(false);
        return true;
    }

    private static async Task<SpecSaveResult> SaveSpecAsync(PerforceService svc, string command, string updatedSpec)
    {
        var result = new SpecSaveResult();
        try
        {
            IReadOnlyList<JsonElement> response = await svc.RunWithInputAsync(command, ["-i"], () => updatedSpec).ConfigureAwait(false);
            string message = string.Join(
                Environment.NewLine,
                response.Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)));

            result.Success = true;
            result.Message = message;
            return result;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to save {Command} spec", command);
            result.Message = ex.Message;
            return result;
        }
    }

    private static string[] BuildReconcileArguments(
        bool previewOnly,
        IReadOnlyList<string> localPaths,
        bool includeEdits,
        bool includeAdds,
        bool includeDeletes,
        bool useIgnoreFile,
        bool detectMoves,
        bool minimizeDigest,
        string? changeId,
        int parallelism)
    {
        var args = new List<string>();

        if (includeEdits)
        {
            args.Add("-e");
        }

        if (includeAdds)
        {
            args.Add("-a");
            args.Add("-f");
        }

        if (includeDeletes)
        {
            args.Add("-d");
        }

        if (!includeEdits && !includeAdds && !includeDeletes)
        {
            args.Add("-e");
            args.Add("-a");
            args.Add("-d");
            args.Add("-f");
        }

        if (!previewOnly && !string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        if (!useIgnoreFile)
        {
            args.Add("-I");
        }

        if (minimizeDigest)
        {
            args.Add("-m");
        }

        if (detectMoves && includeAdds && includeDeletes)
        {
            args.Add("-M");
        }

        if (parallelism > 0)
        {
            args.Add($"--parallel={parallelism}");
        }

        foreach (string localPath in localPaths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            args.Add(NormalizeReconcilePathSpec(localPath));
        }

        return args.ToArray();
    }

    private static string NormalizeReconcilePathSpec(string path)
    {
        string trimmed = path.Trim();
        if (trimmed.Length == 0)
        {
            return trimmed;
        }

        if (trimmed.EndsWith("/...", StringComparison.Ordinal)
            || trimmed.EndsWith("\\...", StringComparison.Ordinal))
        {
            return trimmed;
        }

        if (trimmed.StartsWith("//", StringComparison.Ordinal)
            || trimmed.Contains('*')
            || trimmed.Contains('@')
            || trimmed.Contains('#'))
        {
            return trimmed;
        }

        return Directory.Exists(trimmed)
            ? Path.Combine(trimmed, "...")
            : trimmed;
    }

    internal static IReadOnlyList<ReconcilePreviewRecord> ParseStatusPreviewOutput(
        string output,
        JsonSerializerOptions serializerOptions,
        Serilog.ILogger logger)
    {
        var results = new List<ReconcilePreviewRecord>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                ReconcilePreviewRecord? record = JsonSerializer.Deserialize<ReconcilePreviewRecord>(line, serializerOptions);
                if (record == null || string.IsNullOrWhiteSpace(record.LocalPath))
                {
                    continue;
                }

                results.Add(record);
            }
            catch (Exception ex)
            {
                logger.Warning(ex, "Skipping non-record reconcile preview line: {PreviewLine}", line);
            }
        }

        return results;
    }

    internal static ReconcilePreviewProgress MapNativeReconcileProgress(
        PerforceProgressUpdate update,
        ReconcilePreviewProgressState state)
    {
        ApplyNativeReconcileUpdate(update, state);
        return new ReconcilePreviewProgress
        {
            Phase = state.Phase,
            ItemsTotal = state.ItemsTotal,
            ItemsCompleted = state.ItemsCompleted,
            Description = state.Description
        };
    }

    private static void UpdateReconcileAccumulatorFromNative(
        PerforceProgressUpdate update,
        ReconcilePreviewProgressState state,
        ReconcilePreviewProgressAccumulator accumulator)
    {
        ReconcilePreviewProgress progress = MapNativeReconcileProgress(update, state);
        accumulator.Update(
            progress.Phase,
            progress.ItemsTotal,
            progress.ItemsCompleted,
            progress.Description);
    }

    internal static void ApplyNativeReconcileUpdate(
        PerforceProgressUpdate update,
        ReconcilePreviewProgressState state)
    {
        if (!string.IsNullOrWhiteSpace(update.Description))
        {
            state.Description = update.Description.Trim();
            state.Phase = DetermineReconcilePhase(update.Description, update.Type, state.Phase);
        }

        long totalValue = update.Total;
        long currentValue = update.Done && update.Total > 0 ? update.Total : update.Current;

        if (update.Units is ReconcileProgressUnitsFiles or ReconcileProgressUnitsItems or ReconcileProgressUnitsDirs)
        {
            if (totalValue > 0)
            {
                state.ItemsTotal = Math.Max(state.ItemsTotal, (int)Math.Min(totalValue, int.MaxValue));
            }

            if (currentValue > 0)
            {
                state.ItemsCompleted = Math.Max(state.ItemsCompleted, (int)Math.Min(currentValue, int.MaxValue));
            }
        }

        if (update.Done)
        {
            if (state.ItemsTotal > 0)
            {
                state.ItemsCompleted = Math.Max(state.ItemsCompleted, state.ItemsTotal);
            }

            if (update.Fail == 0)
            {
                state.Phase = ReconcilePreviewPhase.Completed;
            }
        }
    }

    internal static ReconcilePreviewPhase DetermineReconcilePhase(
        string? description,
        int progressType,
        ReconcilePreviewPhase currentPhase)
    {
        if (!string.IsNullOrWhiteSpace(description))
        {
            if (description.Contains("match", StringComparison.OrdinalIgnoreCase)
                || description.Contains("move", StringComparison.OrdinalIgnoreCase))
            {
                return ReconcilePreviewPhase.Matching;
            }

            if (description.Contains("scan", StringComparison.OrdinalIgnoreCase))
            {
                return ReconcilePreviewPhase.Scanning;
            }

            if (description.Contains("reconcil", StringComparison.OrdinalIgnoreCase)
                || description.Contains("add", StringComparison.OrdinalIgnoreCase)
                || description.Contains("edit", StringComparison.OrdinalIgnoreCase)
                || description.Contains("delete", StringComparison.OrdinalIgnoreCase)
                || description.Contains("change", StringComparison.OrdinalIgnoreCase))
            {
                return ReconcilePreviewPhase.Reconciling;
            }
        }

        return progressType switch
        {
            ReconcileProgressTypeDirs => ReconcilePreviewPhase.Scanning,
            ReconcileProgressTypeFiles or ReconcileProgressTypeItems => currentPhase == ReconcilePreviewPhase.Matching
                ? ReconcilePreviewPhase.Matching
                : ReconcilePreviewPhase.Reconciling,
            _ => currentPhase
        };
    }
}
