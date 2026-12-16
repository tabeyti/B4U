using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<StreamRecord>> StreamsAsync(
        this PerforceService svc,
        StreamQuery query,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(StreamsAsync));

        var args = BuildStreamsArgs(query);
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("streams", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<StreamRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(StreamsAsync));
    }

    public static async Task<IReadOnlyList<StreamViewMatchRecord>> FindStreamsMatchingPathAsync(
        this PerforceService svc,
        FindInStreamsRequest request,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FindStreamsMatchingPathAsync));

        if (request.Files.Count == 0)
        {
            return [];
        }

        var args = new List<string> { "--viewmatch" };
        if (request.IncludeDeleted)
        {
            args.Add("-a");
        }

        if (request.IncludeUnloadedTaskStreams)
        {
            args.Add("-U");
        }

        args.AddRange(request.Files);
        args.AddRange(request.StreamPathSpecs);

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("streams", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<StreamViewMatchRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(FindStreamsMatchingPathAsync));
    }

    public static async Task<StreamSpecRecord?> GetStreamSpecAsync(
        this PerforceService svc,
        string stream,
        string? change = null,
        bool includeInherited = false,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetStreamSpecAsync));

        if (string.IsNullOrWhiteSpace(stream))
        {
            return null;
        }

        var args = new List<string> { "-o" };
        if (includeInherited)
        {
            args.Add("-v");
        }

        args.Add(string.IsNullOrWhiteSpace(change) ? stream : $"{stream}@{change}");
        string? raw = await svc.RunRawAsync("stream", args.ToArray()).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(raw) ? null : ParseStreamSpec(raw);
    }

    public static async Task<SpecSaveResult> SaveStreamSpecAsync(
        this PerforceService svc,
        StreamSpecRecord spec,
        bool force,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SaveStreamSpecAsync));

        var result = new SpecSaveResult();
        if (string.IsNullOrWhiteSpace(spec.Stream))
        {
            result.Message = "Stream name is required.";
            return result;
        }

        string template = string.IsNullOrWhiteSpace(spec.RawSpecText)
            ? await svc.RunRawAsync("stream", ["-o", spec.Stream]).ConfigureAwait(false) ?? string.Empty
            : spec.RawSpecText;
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load stream template for '{spec.Stream}'.";
            return result;
        }

        string updatedSpec = ToStreamSpecText(template, spec);
        var args = force ? new[] { "-i", "-f" } : new[] { "-i" };
        return await SaveSpecWithArgsAsync(svc, "stream", args, updatedSpec).ConfigureAwait(false);
    }

    public static async Task<StreamCommandResult> CheckOutCurrentStreamSpecAsync(
        this PerforceService svc,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-So" };
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        return await RunCommandResultAsync(svc, "edit", args).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<OpenedStreamSpecRecord>> OpenedStreamSpecsAsync(
        this PerforceService svc,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-So" };
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("opened", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<OpenedStreamSpecRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(OpenedStreamSpecsAsync));
    }

    public static async Task<StreamCommandResult> ReopenCurrentStreamSpecAsync(
        this PerforceService svc,
        string changeId,
        CancellationToken cancellationToken = default)
    {
        return await RunCommandResultAsync(svc, "reopen", ["-So", "-c", changeId]).ConfigureAwait(false);
    }

    public static async Task<StreamCommandResult> RevertCurrentStreamSpecAsync(
        this PerforceService svc,
        CancellationToken cancellationToken = default)
    {
        return await RunCommandResultAsync(svc, "stream", ["revert"]).ConfigureAwait(false);
    }

    public static async Task<StreamCommandResult> SubmitCurrentStreamSpecOnlyAsync(
        this PerforceService svc,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-So" };
        if (!string.IsNullOrWhiteSpace(description))
        {
            args.Add("-d");
            args.Add(description);
        }

        return await RunCommandResultAsync(svc, "submit", args).ConfigureAwait(false);
    }

    public static async Task<StreamCommandResult> SubmitExcludingStreamSpecAsync(
        this PerforceService svc,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-Sx" };
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        return await RunCommandResultAsync(svc, "submit", args).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<StreamResolvePreviewRecord>> PreviewStreamResolveAsync(
        this PerforceService svc,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("stream", ["resolve", "-o", "-v"]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<StreamResolvePreviewRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(PreviewStreamResolveAsync));
    }

    public static async Task<StreamCommandResult> ResolveCurrentStreamSpecAsync(
        this PerforceService svc,
        StreamResolveMode mode,
        CancellationToken cancellationToken = default)
    {
        string flag = mode switch
        {
            StreamResolveMode.Safe => "-as",
            StreamResolveMode.AutoMerge => "-am",
            StreamResolveMode.ForceTextMerge => "-af",
            StreamResolveMode.AcceptTheirs => "-at",
            StreamResolveMode.AcceptYours => "-ay",
            _ => "-as"
        };

        return await RunCommandResultAsync(svc, "stream", ["resolve", flag]).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<StreamHistoryRecord>> StreamLogAsync(
        this PerforceService svc,
        string stream,
        StreamLogOptions options,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(stream))
        {
            return [];
        }

        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(options.Change))
        {
            args.Add("-c");
            args.Add(options.Change);
        }

        if (options.IncludeInherited)
        {
            args.Add("-i");
        }

        if (options.ContentHistory)
        {
            args.Add("-h");
        }

        if (options.IncludeTime)
        {
            args.Add("-t");
        }

        args.Add(options.FullDescriptions ? "-l" : "-L");
        if (options.MaxResults > 0)
        {
            args.Add("-m");
            args.Add(options.MaxResults.ToString());
        }

        args.Add(stream);
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("streamlog", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<StreamHistoryRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(StreamLogAsync));
    }

    public static async Task<string?> DiffCurrentStreamSpecAsync(
        this PerforceService svc,
        string? streamAtChange = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-So" };
        if (!string.IsNullOrWhiteSpace(streamAtChange))
        {
            args.Add(streamAtChange);
        }

        return await svc.RunRawAsync("diff", args.ToArray()).ConfigureAwait(false);
    }

    public static async Task<string?> MergeStreamAsync(
        this PerforceService svc,
        StreamMergeCopyRequest request,
        CancellationToken cancellationToken = default)
    {
        var args = BuildMergeCopyArgs(request);
        if (!string.IsNullOrWhiteSpace(request.SourceStream))
        {
            args.Add("--from");
            args.Add(request.SourceStream);
        }

        return await svc.RunRawAsync("merge", args.ToArray()).ConfigureAwait(false);
    }

    public static async Task<string?> CopyStreamAsync(
        this PerforceService svc,
        StreamMergeCopyRequest request,
        CancellationToken cancellationToken = default)
    {
        var args = BuildMergeCopyArgs(request);
        if (!string.IsNullOrWhiteSpace(request.Parent))
        {
            args.Add("-P");
            args.Add(request.Parent);
        }

        return await svc.RunRawAsync("copy", args.ToArray()).ConfigureAwait(false);
    }

    public static async Task<IstatRecord?> IstatAsync(
        this PerforceService svc,
        string stream,
        StreamGraphHintScope scope,
        bool allDirections,
        bool reverse,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(stream))
        {
            return null;
        }

        var args = new List<string>();
        if (allDirections)
        {
            args.Add("-a");
        }

        if (reverse)
        {
            args.Add("-r");
        }

        AddScopeFlag(args, scope);
        args.Add(stream);

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("istat", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseSingle<IstatRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(IstatAsync));
    }

    public static async Task<string?> SwitchStreamAsync(
        this PerforceService svc,
        StreamSwitchRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Stream))
        {
            return null;
        }

        var args = new List<string>();
        if (request.ReopenFiles)
        {
            args.Add("-r");
        }

        if (request.NoSync)
        {
            args.Add("--no-sync");
        }

        if (request.AllowUnrelated)
        {
            args.Add("--allow-unrelated");
        }

        if (!string.IsNullOrWhiteSpace(request.ResolveFlag))
        {
            args.Add(request.ResolveFlag);
        }

        args.Add(string.IsNullOrWhiteSpace(request.Change) ? request.Stream : $"{request.Stream}@{request.Change}");
        return await svc.RunRawAsync("switch", args.ToArray()).ConfigureAwait(false);
    }

    public static async Task<string?> ConvertSparseStreamAsync(
        this PerforceService svc,
        bool quiet = false,
        CancellationToken cancellationToken = default)
    {
        var args = quiet ? new[] { "convertsparse", "-q" } : new[] { "convertsparse" };
        return await svc.RunRawAsync("stream", args).ConfigureAwait(false);
    }

    internal static StreamSpecRecord ParseStreamSpec(string raw)
    {
        return new StreamSpecRecord
        {
            Stream = PerforceFormUtilities.ReadSingleField(raw, "Stream"),
            Owner = PerforceFormUtilities.ReadSingleField(raw, "Owner"),
            Name = PerforceFormUtilities.ReadSingleField(raw, "Name"),
            Parent = PerforceFormUtilities.ReadSingleField(raw, "Parent"),
            Type = PerforceFormUtilities.ReadSingleField(raw, "Type"),
            Update = PerforceFormUtilities.ReadSingleField(raw, "Update"),
            Access = PerforceFormUtilities.ReadSingleField(raw, "Access"),
            Description = PerforceFormUtilities.ReadMultilineField(raw, "Description"),
            Options = PerforceFormUtilities.ReadSingleField(raw, "Options"),
            ParentView = PerforceFormUtilities.ReadSingleField(raw, "ParentView"),
            ChangeView = PerforceFormUtilities.ReadMultilineField(raw, "ChangeView"),
            PathsText = PerforceFormUtilities.ReadMultilineField(raw, "Paths"),
            RemappedText = PerforceFormUtilities.ReadMultilineField(raw, "Remapped"),
            IgnoredText = PerforceFormUtilities.ReadMultilineField(raw, "Ignored"),
            ComponentsText = PerforceFormUtilities.ReadMultilineField(raw, "Components"),
            RawSpecText = raw
        };
    }

    internal static string ToStreamSpecText(string template, StreamSpecRecord spec)
    {
        string updatedSpec = template;
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Stream", spec.Stream);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Owner", spec.Owner);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Name", spec.Name);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Parent", spec.Parent);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Type", spec.Type);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Options", spec.Options);
        if (!string.IsNullOrWhiteSpace(spec.ParentView))
        {
            updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "ParentView", spec.ParentView);
        }

        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Description", spec.Description);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Paths", spec.PathsText);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Remapped", spec.RemappedText);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Ignored", spec.IgnoredText);
        if (!string.IsNullOrWhiteSpace(spec.ChangeView))
        {
            updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "ChangeView", spec.ChangeView);
        }

        if (!string.IsNullOrWhiteSpace(spec.ComponentsText))
        {
            updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Components", spec.ComponentsText);
        }

        return updatedSpec;
    }

    internal static IReadOnlyList<string> BuildStreamsArgs(StreamQuery query)
    {
        var args = new List<string>();
        if (query.IncludeDeleted)
        {
            args.Add("-a");
        }

        if (query.IncludeUnloadedTaskStreams)
        {
            args.Add("-U");
        }

        if (query.MaxResults > 0)
        {
            args.Add("-m");
            args.Add(query.MaxResults.ToString());
        }

        if (!string.IsNullOrWhiteSpace(query.Fields))
        {
            args.Add("-T");
            args.Add(query.Fields);
        }

        if (!string.IsNullOrWhiteSpace(query.Filter))
        {
            args.Add("-F");
            args.Add(query.Filter);
        }

        args.Add(string.IsNullOrWhiteSpace(query.PathSpec) ? "//..." : query.PathSpec);
        return args;
    }

    private static List<string> BuildMergeCopyArgs(StreamMergeCopyRequest request)
    {
        var args = new List<string>();
        if (request.Preview)
        {
            args.Add("-n");
        }

        if (request.Force)
        {
            args.Add("-F");
        }

        if (!string.IsNullOrWhiteSpace(request.ChangeId))
        {
            args.Add("-c");
            args.Add(request.ChangeId);
        }

        AddScopeFlag(args, request.Scope);
        args.Add("-S");
        args.Add(request.Stream);
        if (request.Reverse)
        {
            args.Add("-r");
        }

        return args;
    }

    private static void AddScopeFlag(List<string> args, StreamGraphHintScope scope)
    {
        if (scope == StreamGraphHintScope.FilesOnly)
        {
            args.Add("-Af");
        }
        else if (scope == StreamGraphHintScope.SpecOnly)
        {
            args.Add("-As");
        }
    }

    private static async Task<StreamCommandResult> RunCommandResultAsync(
        PerforceService svc,
        string command,
        IReadOnlyList<string> args)
    {
        string? output = await svc.RunRawAsync(command, args.ToArray()).ConfigureAwait(false);
        return new StreamCommandResult
        {
            Success = !string.IsNullOrWhiteSpace(output)
                      && !output.Contains("error", StringComparison.OrdinalIgnoreCase)
                      && !output.Contains("can't", StringComparison.OrdinalIgnoreCase)
                      && !output.Contains("failed", StringComparison.OrdinalIgnoreCase),
            Message = output ?? string.Empty
        };
    }

    private static async Task<SpecSaveResult> SaveSpecWithArgsAsync(
        PerforceService svc,
        string command,
        string[] args,
        string updatedSpec)
    {
        var result = new SpecSaveResult();
        try
        {
            string? response = await svc.RunCliTextWithInputAsync(
                command,
                args,
                () => updatedSpec.EndsWith('\n') ? updatedSpec : $"{updatedSpec}\n").ConfigureAwait(false);
            string message = response ?? string.Empty;
            result.Success = !string.IsNullOrWhiteSpace(message)
                && !message.Contains("error", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("can't", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("failed", StringComparison.OrdinalIgnoreCase);
            result.Message = string.IsNullOrWhiteSpace(message)
                ? $"No response returned while saving {command} spec."
                : message;
            return result;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to save {Command} spec", command);
            result.Message = ex.Message;
            return result;
        }
    }
}
