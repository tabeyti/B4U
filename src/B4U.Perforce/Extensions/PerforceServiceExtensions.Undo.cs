using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Core.Extensions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Undo Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    private static readonly Regex UndoOpenedLineRegex = new(
        @"^(?<file>//.+?)(?:#(?<rev>[^#\s]+))?\s+-\s+(?<message>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex UndoUndidLineRegex = new(
        @"^\.\.\.\s+undid\s+(?<file>//.+?)(?:#(?<rev>\S+))?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// Previews undoing a submitted changelist without opening files.
    /// </summary>
    public static async Task<UndoResult> PreviewUndoChangeAsync(
        this PerforceService svc,
        string sourceChangeId,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(PreviewUndoChangeAsync));
        return await RunUndoSpecAsync(
            svc,
            sourceChangeId,
            string.IsNullOrWhiteSpace(sourceChangeId) ? string.Empty : $"@{sourceChangeId.Trim()}",
            targetChangeId: null,
            previewOnly: true,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens files that undo the submitted changelist into the target pending changelist.
    /// </summary>
    public static async Task<UndoResult> UndoChangeAsync(
        this PerforceService svc,
        string sourceChangeId,
        string? targetChangeId,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(UndoChangeAsync));
        return await RunUndoSpecAsync(
            svc,
            sourceChangeId,
            string.IsNullOrWhiteSpace(sourceChangeId) ? string.Empty : $"@{sourceChangeId.Trim()}",
            targetChangeId,
            previewOnly: false,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Previews undoing one depot file revision spec without opening files.
    /// </summary>
    public static async Task<UndoResult> PreviewUndoFileAsync(
        this PerforceService svc,
        string sourceFileSpec,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(PreviewUndoFileAsync));
        return await RunUndoSpecAsync(
            svc,
            sourceFileSpec,
            sourceFileSpec,
            targetChangeId: null,
            previewOnly: true,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens files that undo one depot file revision spec into the target pending changelist.
    /// </summary>
    public static async Task<UndoResult> UndoFileAsync(
        this PerforceService svc,
        string sourceFileSpec,
        string? targetChangeId,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(UndoFileAsync));
        return await RunUndoSpecAsync(
            svc,
            sourceFileSpec,
            sourceFileSpec,
            targetChangeId,
            previewOnly: false,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<UndoResult> RunUndoSpecAsync(
        PerforceService svc,
        string sourceId,
        string sourceSpec,
        string? targetChangeId,
        bool previewOnly,
        CancellationToken cancellationToken)
    {
        var result = new UndoResult
        {
            SourceChangeId = sourceId ?? string.Empty,
            TargetChangeId = string.IsNullOrWhiteSpace(targetChangeId) ? "default" : targetChangeId
        };

        if (string.IsNullOrWhiteSpace(sourceSpec))
        {
            AddUndoIssue(result, null, "No undo source was provided.", PerforceIssueSeverity.Error);
            result.Success = false;
            return result;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var args = new List<string>();
        if (previewOnly)
        {
            args.Add("-n");
        }

        if (!previewOnly
            && !string.IsNullOrWhiteSpace(targetChangeId)
            && !string.Equals(targetChangeId, "default", StringComparison.OrdinalIgnoreCase))
        {
            args.Add("-c");
            args.Add(targetChangeId);
        }

        args.Add(sourceSpec.Trim());

        try
        {
            string? output = await svc.RunAsync("undo", args.ToArray()).ConfigureAwait(false);
            result.RawOutput = output ?? string.Empty;
            ParseUndoOutput(result, result.RawOutput, svc.SerializerOptions);
        }
        catch (PerforceException ex)
        {
            svc.Logger.Error(ex, "Failed to undo source {UndoSource}", sourceSpec);
            AddUndoIssue(result, sourceSpec, ex.Message, ClassifyUndoIssueSeverity(ex.Message));
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to undo source {UndoSource}", sourceSpec);
            AddUndoIssue(result, sourceSpec, ex.Message, PerforceIssueSeverity.Error);
        }

        result.AffectedCount = result.Records.Count(record => !string.IsNullOrWhiteSpace(record.DepotFile));
        result.Success = !result.HasErrors;
        return result;
    }

    internal static void ParseUndoOutput(
        UndoResult result,
        string output,
        JsonSerializerOptions serializerOptions)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return;
        }

        foreach (string rawLine in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (TryParseUndoJsonLine(result, line, serializerOptions))
            {
                continue;
            }

            ParseUndoTextLine(result, line);
        }
    }

    private static bool TryParseUndoJsonLine(
        UndoResult result,
        string line,
        JsonSerializerOptions serializerOptions)
    {
        if (!line.StartsWith('{') && !line.StartsWith('"'))
        {
            return false;
        }

        if (line.TryDeserialize(serializerOptions, out JsonElement element))
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                ParseUndoTextLine(result, element.GetString() ?? string.Empty);
                return true;
            }

            string message = GetJsonString(element, "message", "Message", "data", "Data");
            string depotFile = GetJsonString(element, "depotFile", "DepotFile");
            string rev = GetJsonString(element, "rev", "Rev", "revision", "Revision");
            string action = GetJsonString(element, "action", "Action");
            string type = GetJsonString(element, "type", "Type", "fileType", "FileType");

            if (!string.IsNullOrWhiteSpace(depotFile))
            {
                result.Records.Add(new UndoPreviewRecord
                {
                    DepotFile = depotFile,
                    Revision = rev,
                    Action = NormalizeUndoAction(action, message),
                    Type = type,
                    Message = message,
                    Severity = ClassifyUndoIssueSeverity(message).ToString()
                });
                return true;
            }

            if (!string.IsNullOrWhiteSpace(message))
            {
                ParseUndoTextLine(result, message);
                return true;
            }

            return true;
        }

        return false;
    }

    private static void ParseUndoTextLine(UndoResult result, string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        Match openedMatch = UndoOpenedLineRegex.Match(line);
        if (openedMatch.Success)
        {
            string message = openedMatch.Groups["message"].Value.Trim();
            result.Records.Add(new UndoPreviewRecord
            {
                DepotFile = openedMatch.Groups["file"].Value.Trim(),
                Revision = openedMatch.Groups["rev"].Value.Trim(),
                Action = NormalizeUndoAction(string.Empty, message),
                Message = message,
                Severity = ClassifyUndoIssueSeverity(message).ToString()
            });
            return;
        }

        Match undidMatch = UndoUndidLineRegex.Match(line);
        if (undidMatch.Success)
        {
            string depotFile = undidMatch.Groups["file"].Value.Trim();
            UndoPreviewRecord? existing = result.Records.FirstOrDefault(record =>
                string.Equals(record.DepotFile, depotFile, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.Message = string.IsNullOrWhiteSpace(existing.Message)
                    ? line
                    : $"{existing.Message}; {line}";
                return;
            }

            result.Records.Add(new UndoPreviewRecord
            {
                DepotFile = depotFile,
                Revision = undidMatch.Groups["rev"].Value.Trim(),
                Action = "integrate",
                Message = line,
                Severity = PerforceIssueSeverity.Info.ToString()
            });
            return;
        }

        PerforceIssueSeverity severity = ClassifyUndoIssueSeverity(line);
        if (severity == PerforceIssueSeverity.Info)
        {
            result.Records.Add(new UndoPreviewRecord
            {
                Message = line,
                Severity = severity.ToString()
            });
            return;
        }

        AddUndoIssue(result, null, line, severity);
    }

    private static string GetJsonString(JsonElement element, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (element.TryGetProperty(propertyName, out JsonElement property))
            {
                return property.ValueKind switch
                {
                    JsonValueKind.String => property.GetString() ?? string.Empty,
                    JsonValueKind.Number => property.ToString(),
                    _ => string.Empty
                };
            }
        }

        return string.Empty;
    }

    private static string NormalizeUndoAction(string action, string message)
    {
        if (!string.IsNullOrWhiteSpace(action))
        {
            return action.Trim();
        }

        if (message.Contains("opened for", StringComparison.OrdinalIgnoreCase))
        {
            int index = message.LastIndexOf("opened for", StringComparison.OrdinalIgnoreCase);
            return message[(index + "opened for".Length)..].Trim();
        }

        return "integrate";
    }

    private static void AddUndoIssue(
        UndoResult result,
        string? target,
        string message,
        PerforceIssueSeverity severity)
    {
        result.Issues.Add(new PerforceIssue(target, message, severity));
        result.Records.Add(new UndoPreviewRecord
        {
            Message = message,
            Severity = severity.ToString()
        });
    }

    private static PerforceIssueSeverity ClassifyUndoIssueSeverity(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return PerforceIssueSeverity.Info;
        }

        if (message.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot", StringComparison.OrdinalIgnoreCase)
            || message.Contains("error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("invalid", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Error;
        }

        if (message.Contains("warning", StringComparison.OrdinalIgnoreCase)
            || message.Contains("resolve", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Warning;
        }

        return PerforceIssueSeverity.Info;
    }
}
