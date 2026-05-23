using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Label Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Lists labels on the server using <c>p4 labels -t</c>.
    /// </summary>
    public static async Task<IReadOnlyList<LabelRecord>> LabelsAsync(
        this PerforceService svc,
        LabelQuery query,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(LabelsAsync));

        var args = new List<string> { "-t" };
        if (query.CurrentUserOnly)
        {
            args.Add("--me");
        }

        if (!string.IsNullOrWhiteSpace(query.User))
        {
            args.Add("-u");
            args.Add(query.User);
        }

        if (!string.IsNullOrWhiteSpace(query.NameFilter))
        {
            args.Add("-e");
            args.Add(query.NameFilter);
        }

        if (!string.IsNullOrWhiteSpace(query.NameFilterCaseInsensitive))
        {
            args.Add("-E");
            args.Add(query.NameFilterCaseInsensitive);
        }

        if (query.MaxResults > 0)
        {
            args.Add("-m");
            args.Add(query.MaxResults.ToString());
        }

        if (query.IncludeAllServers)
        {
            args.Add("-a");
        }

        if (!string.IsNullOrWhiteSpace(query.ServerId))
        {
            args.Add("-s");
            args.Add(query.ServerId);
        }

        if (query.IncludeUnloaded)
        {
            args.Add("-U");
        }

        if (query.IncludeAutoreload)
        {
            args.Add("-R");
        }

        if (!string.IsNullOrWhiteSpace(query.FileSpec))
        {
            args.Add(query.FileSpec);
        }

        string? output = await svc.RunAsync("labels", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<LabelRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(LabelsAsync));
    }

    /// <summary>
    /// Gets a label spec form by label name.
    /// </summary>
    public static async Task<LabelSpecRecord?> GetLabelSpecAsync(
        this PerforceService svc,
        string labelName,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetLabelSpecAsync));

        if (string.IsNullOrWhiteSpace(labelName))
        {
            return null;
        }

        string? raw = await svc.RunRawAsync("label", ["-o", labelName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            return ParseLabelSpec(raw);
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to parse label spec for {LabelName}", labelName);
            return null;
        }
    }

    /// <summary>
    /// Creates or updates a label spec via <c>p4 label -i</c>.
    /// </summary>
    public static async Task<LabelOperationResult> SaveLabelSpecAsync(
        this PerforceService svc,
        LabelSpecRecord spec,
        LabelSaveOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SaveLabelSpecAsync));
        var result = new LabelOperationResult();

        if (string.IsNullOrWhiteSpace(spec.Label))
        {
            result.Message = "Label name is required.";
            return result;
        }

        string? template = await svc.RunRawAsync("label", ["-o", spec.Label]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load label template for '{spec.Label}'.";
            return result;
        }

        string updatedSpec;
        try
        {
            updatedSpec = UpdateLabelSpecText(template, spec);
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to update label spec text for {Label}", spec.Label);
            result.Message = ex.Message;
            return result;
        }

        var args = new List<string>();
        if (options?.Force == true)
        {
            args.Add("-f");
        }

        if (options?.Global == true)
        {
            args.Add("-g");
        }

        args.Add("-i");

        try
        {
            string? response = await svc.RunCliTextWithInputAsync(
                "label",
                args.ToArray(),
                () => updatedSpec.EndsWith('\n') ? updatedSpec : $"{updatedSpec}\n").ConfigureAwait(false);
            string message = response ?? string.Empty;
            result.Success = !string.IsNullOrWhiteSpace(message)
                && !message.Contains("error", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("can't", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("failed", StringComparison.OrdinalIgnoreCase);
            result.Message = string.IsNullOrWhiteSpace(message)
                ? $"No response returned while saving label '{spec.Label}'."
                : message;
            result.OutputLines = SplitOutputLines(message);
            return result;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to save label spec for {Label}", spec.Label);
            result.Message = ex.Message;
            return result;
        }
    }

    /// <summary>
    /// Deletes a label with optional force and global flags.
    /// </summary>
    public static async Task<LabelOperationResult> DeleteLabelAsync(
        this PerforceService svc,
        string labelName,
        bool force = false,
        bool global = false,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DeleteLabelAsync));
        var result = new LabelOperationResult();

        if (string.IsNullOrWhiteSpace(labelName))
        {
            result.Message = "Label name is required.";
            return result;
        }

        var args = new List<string>();
        if (force)
        {
            args.Add("-f");
        }

        if (global)
        {
            args.Add("-g");
        }

        args.Add("-d");
        args.Add(labelName);

        try
        {
            string? output = await svc.RunRawAsync("label", args.ToArray()).ConfigureAwait(false);
            string message = output ?? string.Empty;
            result.Success = !string.IsNullOrWhiteSpace(message)
                && !message.Contains("error", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("can't", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("failed", StringComparison.OrdinalIgnoreCase);
            result.Message = message;
            result.OutputLines = SplitOutputLines(message);
            return result;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to delete label '{LabelName}'", labelName);
            result.Message = ex.Message;
            return result;
        }
    }

    /// <summary>
    /// Lists files in a label via <c>p4 files @label</c>.
    /// </summary>
    public static async Task<IReadOnlyList<FilesFileRecord>> LabelFilesAsync(
        this PerforceService svc,
        string labelName,
        int? maxFiles = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(LabelFilesAsync));

        if (string.IsNullOrWhiteSpace(labelName))
        {
            return [];
        }

        var args = new List<string>();
        if (maxFiles is > 0)
        {
            args.Add("-m");
            args.Add(maxFiles.Value.ToString());
        }

        args.Add($"@{labelName}");
        string? output = await svc.RunRawAsync("files", args.ToArray()).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        return ParseFilesOutput(output);
    }

    /// <summary>
    /// Applies or removes a label on file specs using <c>p4 tag</c>.
    /// </summary>
    public static async Task<LabelOperationResult> TagFilesWithLabelAsync(
        this PerforceService svc,
        string labelName,
        IReadOnlyList<string> fileSpecs,
        LabelTagOptions options,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(TagFilesWithLabelAsync));
        var result = new LabelOperationResult
        {
            IsPreview = options.PreviewOnly
        };

        if (string.IsNullOrWhiteSpace(labelName))
        {
            result.Message = "Label name is required.";
            return result;
        }

        if (fileSpecs is null || fileSpecs.Count == 0)
        {
            result.Message = "At least one file spec is required.";
            return result;
        }

        var args = BuildTagArguments(labelName, fileSpecs, options);
        string? output = await svc.RunRawAsync("tag", args.ToArray()).ConfigureAwait(false);
        string message = output ?? string.Empty;
        result.Success = string.IsNullOrWhiteSpace(message)
            || (!message.Contains("error", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("can't", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("failed", StringComparison.OrdinalIgnoreCase));
        result.Message = message;
        result.OutputLines = SplitOutputLines(message);
        return result;
    }

    /// <summary>
    /// Copies current workspace revisions into a static label using <c>p4 labelsync</c>.
    /// </summary>
    public static async Task<LabelOperationResult> SyncLabelFromWorkspaceAsync(
        this PerforceService svc,
        string labelName,
        IReadOnlyList<string> fileSpecs,
        LabelSyncOptions options,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SyncLabelFromWorkspaceAsync));
        var result = new LabelOperationResult
        {
            IsPreview = options.PreviewOnly
        };

        if (string.IsNullOrWhiteSpace(labelName))
        {
            result.Message = "Label name is required.";
            return result;
        }

        if (fileSpecs is null || fileSpecs.Count == 0)
        {
            result.Message = "At least one file spec is required.";
            return result;
        }

        var args = BuildLabelSyncArguments(labelName, fileSpecs, options);
        string? output = await svc.RunRawAsync("labelsync", args.ToArray()).ConfigureAwait(false);
        string message = output ?? string.Empty;
        result.Success = string.IsNullOrWhiteSpace(message)
            || (!message.Contains("error", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("can't", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("failed", StringComparison.OrdinalIgnoreCase));
        result.Message = message;
        result.OutputLines = SplitOutputLines(message);
        return result;
    }

    internal static LabelSpecRecord ParseLabelSpec(string raw)
    {
        PerforceFormUtilities.PerforceFormDocument doc = PerforceFormUtilities.Parse(raw);
        return new LabelSpecRecord
        {
            Label = doc.GetSingleLine("Label"),
            Owner = doc.GetSingleLine("Owner"),
            Description = doc.GetMultiline("Description"),
            Options = doc.GetSingleLine("Options"),
            Revision = doc.GetSingleLine("Revision"),
            ServerId = doc.GetSingleLine("ServerID"),
            Update = doc.GetSingleLine("Update"),
            Access = doc.GetSingleLine("Access"),
            ViewText = doc.GetMultiline("View"),
            RawText = raw
        };
    }

    internal static string UpdateLabelSpecText(string originalSpec, LabelSpecRecord spec)
    {
        PerforceFormUtilities.PerforceFormDocument doc = PerforceFormUtilities.Parse(originalSpec);
        doc.SetSingleLine("Label", spec.Label);
        if (!string.IsNullOrWhiteSpace(spec.Owner))
        {
            doc.SetSingleLine("Owner", spec.Owner);
        }

        doc.SetSingleLine("Options", spec.Options);
        doc.SetSingleLine("Revision", spec.Revision);
        doc.SetSingleLine("ServerID", spec.ServerId);
        doc.SetMultiline("Description", spec.Description);
        doc.SetMultiline("View", spec.ViewText);
        return doc.ToText();
    }

    internal static IReadOnlyList<string> BuildTagArguments(
        string labelName,
        IReadOnlyList<string> fileSpecs,
        LabelTagOptions options)
    {
        var args = new List<string>();
        if (options.Remove)
        {
            args.Add("-d");
        }

        if (options.Global)
        {
            args.Add("-g");
        }

        if (options.PreviewOnly)
        {
            args.Add("-n");
        }

        if (options.Unloaded)
        {
            args.Add("-U");
        }

        args.Add("-l");
        args.Add(labelName);
        args.AddRange(fileSpecs);
        return args;
    }

    internal static IReadOnlyList<string> BuildLabelSyncArguments(
        string labelName,
        IReadOnlyList<string> fileSpecs,
        LabelSyncOptions options)
    {
        var args = new List<string>();
        if (options.Add)
        {
            args.Add("-a");
        }

        if (options.Delete)
        {
            args.Add("-d");
        }

        if (options.Global)
        {
            args.Add("-g");
        }

        if (options.PreviewOnly)
        {
            args.Add("-n");
        }

        if (options.Quiet)
        {
            args.Add("-q");
        }

        args.Add("-l");
        args.Add(labelName);
        args.AddRange(fileSpecs);
        return args;
    }

    private static IReadOnlyList<FilesFileRecord> ParseFilesOutput(string output)
    {
        var results = new List<FilesFileRecord>();
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = line.Trim();
            int hashIndex = trimmed.IndexOf('#');
            int dashIndex = trimmed.IndexOf(" - ", StringComparison.Ordinal);
            if (hashIndex <= 0 || dashIndex <= hashIndex + 1)
            {
                continue;
            }

            string depotFile = trimmed[..hashIndex];
            string rev = trimmed[(hashIndex + 1)..dashIndex].Trim();
            string remainder = trimmed[(dashIndex + 3)..];
            string[] segments = remainder.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 4 || !string.Equals(segments[1], "change", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string action = segments[0];
            string change = segments[2];
            string type = string.Join(' ', segments[3..]).Trim();
            type = type.TrimStart('(').TrimEnd(')');
            results.Add(new FilesFileRecord
            {
                DepotFile = depotFile,
                Rev = rev,
                Action = action,
                Change = change,
                Type = type
            });
        }

        return results;
    }

    private static IReadOnlyList<string> SplitOutputLines(string output) =>
        output
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
