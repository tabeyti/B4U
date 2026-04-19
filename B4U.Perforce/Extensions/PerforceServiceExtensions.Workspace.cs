using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Workspace (client) Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<WorkspaceRecord>> WorkspacesAsync(
        this PerforceService svc,
        string? user = null,
        string? workspaceNameFilter = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(WorkspacesAsync));
        var results = new List<WorkspaceRecord>();
        var args = new List<string>();

        if (!string.IsNullOrWhiteSpace(user))
        {
            args.Add("-u");
            args.Add(user);
        }

        if (!string.IsNullOrWhiteSpace(workspaceNameFilter))
        {
            args.Add("-e");
            args.Add($"*{workspaceNameFilter}*");
        }

        string? output = await svc.RunAsync("clients", args.ToArray()).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var rec = JsonSerializer.Deserialize<WorkspaceRecord>(line, svc.SerializerOptions);
                if (rec is null)
                {
                    continue;
                }

                results.Add(rec);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing workspace records");
            return [];
        }

        return results;
    }

    /// <summary>
    /// Gets full workspace spec for the provided workspace name using "p4 client -o".
    /// </summary>
    public static async Task<WorkspaceSpecRecord?> GetWorkspaceSpecAsync(
        this PerforceService svc,
        string workspaceName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(workspaceName))
        {
            return null;
        }

        string? raw = await svc.RunRawAsync("client", ["-o", workspaceName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return ParseWorkspaceSpec(raw);
    }

    /// <summary>
    /// Saves a workspace spec by loading a template/existing spec and submitting it through "p4 client -i".
    /// </summary>
    public static async Task<WorkspaceSaveResult> SaveWorkspaceSpecAsync(
        this PerforceService svc,
        WorkspaceSpecRecord spec,
        CancellationToken cancellationToken = default)
    {
        var result = new WorkspaceSaveResult { Success = false };

        if (string.IsNullOrWhiteSpace(spec.Client))
        {
            result.Message = "Workspace name is required.";
            return result;
        }

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
        {
            result.Message = "Perforce connection not configured.";
            return result;
        }

        string? template = await svc.RunRawAsync("client", ["-o", spec.Client]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load workspace template for '{spec.Client}'.";
            return result;
        }

        string updatedSpec = UpdateWorkspaceSpecText(template, spec);
        try
        {
            IReadOnlyList<JsonElement> response = await svc.RunWithInputAsync(
                "client",
                ["-i"],
                () => updatedSpec).ConfigureAwait(false);

            string message = string.Join(
                Environment.NewLine,
                response.Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)));

            result.Success = true;
            result.Message = string.IsNullOrWhiteSpace(message)
                ? $"Workspace '{spec.Client}' saved."
                : message;
            return result;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to save workspace spec for {Workspace}", spec.Client);
            result.Message = ex.Message;
            return result;
        }
    }

    private static WorkspaceSpecRecord ParseWorkspaceSpec(string raw)
    {
        var spec = new WorkspaceSpecRecord
        {
            Client = ReadSingleField(raw, "Client"),
            Owner = ReadSingleField(raw, "Owner"),
            Host = ReadSingleField(raw, "Host"),
            Root = ReadSingleField(raw, "Root"),
            Stream = ReadSingleField(raw, "Stream"),
            Options = ReadSingleField(raw, "Options"),
            SubmitOptions = ReadSingleField(raw, "SubmitOptions"),
            LineEnd = ReadSingleField(raw, "LineEnd"),
            Description = ReadMultilineField(raw, "Description"),
            ViewText = ReadMultilineField(raw, "View")
        };

        return spec;
    }

    private static string ReadSingleField(string raw, string fieldName)
    {
        string pattern = $"^{Regex.Escape(fieldName)}:\\s*(.*)$";
        Match match = Regex.Match(raw, pattern, RegexOptions.Multiline);
        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }

    private static string ReadMultilineField(string raw, string fieldName)
    {
        string startPattern = $"^{Regex.Escape(fieldName)}:\\s*$";
        Match start = Regex.Match(raw, startPattern, RegexOptions.Multiline);
        if (!start.Success)
        {
            return string.Empty;
        }

        int index = start.Index + start.Length;
        string tail = raw[index..];
        string[] lines = tail.Split('\n');

        var buffer = new StringBuilder();
        foreach (string line in lines)
        {
            string clean = line.TrimEnd('\r');
            if (clean.Length == 0)
            {
                if (buffer.Length > 0)
                {
                    buffer.AppendLine();
                }
                continue;
            }

            if (!clean.StartsWith('\t'))
            {
                break;
            }

            if (buffer.Length > 0)
            {
                buffer.AppendLine();
            }

            buffer.Append(clean.TrimStart('\t'));
        }

        return buffer.ToString();
    }

    private static string UpdateWorkspaceSpecText(string originalSpec, WorkspaceSpecRecord spec)
    {
        string updated = originalSpec;
        updated = ReplaceSingleLineField(updated, "Client", spec.Client);
        if (!string.IsNullOrWhiteSpace(spec.Owner))
        {
            updated = ReplaceSingleLineField(updated, "Owner", spec.Owner);
        }
        updated = ReplaceSingleLineField(updated, "Host", spec.Host);
        updated = ReplaceSingleLineField(updated, "Root", spec.Root);
        updated = ReplaceSingleLineField(updated, "Stream", spec.Stream);
        if (!string.IsNullOrWhiteSpace(spec.Options))
        {
            updated = ReplaceSingleLineField(updated, "Options", spec.Options);
        }
        if (!string.IsNullOrWhiteSpace(spec.SubmitOptions))
        {
            updated = ReplaceSingleLineField(updated, "SubmitOptions", spec.SubmitOptions);
        }
        if (!string.IsNullOrWhiteSpace(spec.LineEnd))
        {
            updated = ReplaceSingleLineField(updated, "LineEnd", spec.LineEnd);
        }

        updated = ReplaceMultilineField(updated, "Description", spec.Description);
        updated = ReplaceMultilineField(updated, "View", spec.ViewText);
        return updated;
    }

    private static string ReplaceSingleLineField(string raw, string fieldName, string value)
    {
        string pattern = $"^{Regex.Escape(fieldName)}:\\s*.*$";
        string replacement = $"{fieldName}: {value}";
        if (Regex.IsMatch(raw, pattern, RegexOptions.Multiline))
        {
            return Regex.Replace(raw, pattern, replacement, RegexOptions.Multiline);
        }

        return $"{raw.TrimEnd()}{Environment.NewLine}{replacement}{Environment.NewLine}";
    }

    private static string ReplaceMultilineField(string raw, string fieldName, string value)
    {
        string[] lines = raw.Replace("\r\n", "\n").Split('\n');
        var output = new List<string>(lines.Length + 8);
        bool replaced = false;
        bool skippingOldFieldBody = false;

        foreach (string originalLine in lines)
        {
            string line = originalLine.TrimEnd('\r');

            if (!replaced && string.Equals(line.Trim(), $"{fieldName}:", StringComparison.Ordinal))
            {
                output.Add($"{fieldName}:");
                string normalized = (value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
                string[] descLines = normalized.Split('\n');
                foreach (string descLine in descLines)
                {
                    output.Add($"\t{descLine}");
                }
                output.Add(string.Empty);
                replaced = true;
                skippingOldFieldBody = true;
                continue;
            }

            if (skippingOldFieldBody)
            {
                if (line.StartsWith('\t') || string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                skippingOldFieldBody = false;
            }

            output.Add(line);
        }

        if (!replaced)
        {
            output.Add($"{fieldName}:");
            string normalized = (value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (string descLine in normalized.Split('\n'))
            {
                output.Add($"\t{descLine}");
            }
            output.Add(string.Empty);
        }

        return string.Join('\n', output);
    }
}
