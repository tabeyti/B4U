using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Core.Extensions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Changelist-related Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<ChangeRecord>> GetChanges(this PerforceService svc, string path, string startChangeId, string endChangeId, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetChanges));

        if (string.Compare(startChangeId, endChangeId, StringComparison.Ordinal) > 0)
        {
            (startChangeId, endChangeId) = (endChangeId, startChangeId);
        }

        return await svc.GetChanges($"{path}@{startChangeId},@{endChangeId}", cancellationToken).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<ChangeRecord>> GetRecentChanges(
        this PerforceService svc,
        string path,
        int maxResults = 1000,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetRecentChanges));
        int normalizedMaxResults = NormalizeMaxResults(maxResults);

        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync("changes",
            ["-s", "submitted", "-l", "-m", normalizedMaxResults.ToString(), "-t", path]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetRecentChanges));
    }

    /// <summary>
    /// Gets the newest submitted changelist represented by the have revisions of the supplied paths.
    /// </summary>
    public static async Task<ChangeRecord?> GetLatestHaveChangeAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetLatestHaveChangeAsync));
        IReadOnlyList<string> args = BuildLatestHaveChangeArgs(paths);
        IReadOnlyList<JsonElement> records = await svc
            .RunRecordsAsync("changes", args, cancellationToken)
            .ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
                records,
                svc.SerializerOptions,
                svc.Logger,
                nameof(GetLatestHaveChangeAsync))
            .FirstOrDefault();
    }

    internal static IReadOnlyList<string> BuildLatestHaveChangeArgs(IReadOnlyList<string> paths)
    {
        var args = new List<string>(paths.Count + 5)
        {
            "-s",
            "submitted",
            "-m",
            "1",
            "-t"
        };

        for (int index = 0; index < paths.Count; index++)
        {
            string path = paths[index];
            if (string.IsNullOrWhiteSpace(path) || path[0] is '@' or '#')
            {
                continue;
            }

            int revisionIndex = path.IndexOfAny(['#', '@']);
            string normalizedPath = revisionIndex >= 0 ? path[..revisionIndex] : path;
            args.Add($"{normalizedPath}#have");
        }

        if (args.Count == 5)
        {
            args.Add("//...#have");
        }

        return args;
    }

    public static async Task<IReadOnlyList<ChangeRecord>> GetRecentChangesByUser(
        this PerforceService svc,
        string user,
        int maxResults = 1000,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetRecentChangesByUser));
        int normalizedMaxResults = NormalizeMaxResults(maxResults);

        if (string.IsNullOrWhiteSpace(user))
        {
            return [];
        }

        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync(
            "changes",
            ["-s", "submitted", "-l", "-m", normalizedMaxResults.ToString(), "-t", "-u", user]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetRecentChangesByUser));
    }

    public static async Task<IReadOnlyList<ChangeRecord>> GetPendingChanges(this PerforceService svc)
    {
        return await svc.GetPendingChangesForUserAsync(svc.User ?? string.Empty).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets all pending changelists for a specific user.
    /// </summary>
    public static async Task<IReadOnlyList<ChangeRecord>> GetPendingChangesForUserAsync(this PerforceService svc, string user)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetPendingChangesForUserAsync));
        if (string.IsNullOrWhiteSpace(user))
        {
            return [];
        }

        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync("changes", ["-s", "pending", "-l", "-u", user]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetPendingChangesForUserAsync));
    }

    /// <summary>
    /// Gets all pending changelists for the current user and ensures the default changelist
    /// is always present at the top of the returned list.
    /// </summary>
    public static async Task<IReadOnlyList<ChangeRecord>> GetPendingChangesIncludingDefaultAsync(this PerforceService svc, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ChangeRecord> pendingChanges = await svc.GetPendingChanges().ConfigureAwait(false);
        ChangeRecord defaultChange = await svc.GetDefaultPendingChangeAsync(cancellationToken).ConfigureAwait(false);

        var results = new List<ChangeRecord>(pendingChanges.Count + 1) { defaultChange };
        foreach (ChangeRecord change in pendingChanges)
        {
            if (IsDefaultChangeId(change.Change))
            {
                continue;
            }

            results.Add(change);
        }

        return results;
    }

    /// <summary>
    /// Returns a synthetic default changelist record used to keep default visible in the Pending list.
    /// </summary>
    public static Task<ChangeRecord> GetDefaultPendingChangeAsync(this PerforceService svc, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetDefaultPendingChangeAsync));
        return Task.FromResult(BuildFallbackDefaultChangeRecord(svc));
    }

    public static async Task<IReadOnlyList<ChangeRecord>> GetChanges(this PerforceService svc, string path, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetChanges));
        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync("changes", ["-l", $"{path}"]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(GetChanges));
    }

    /// <summary>
    /// Fetches changelist metadata for multiple changelists by ID using <c>p4 changes -e</c>.
    /// This is lighter than <c>p4 describe</c> because it does not return file lists.
    /// </summary>
    public static async Task<IReadOnlyList<ChangeRecord>> ChangesAsync(
        this PerforceService svc,
        IEnumerable<string> changeIds,
        string file = "",
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ChangesAsync));
        List<string> idList = changeIds.Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
        if (idList.Count == 0)
        {
            return [];
        }

        List<string> args = ["-l"];
        foreach (string id in idList)
        {
            args.Add("-e");
            args.Add(id);
        }

        if (!string.IsNullOrWhiteSpace(file))
        {
            args.Add(file);
        }

        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync("changes", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(ChangesAsync));
    }

    /// <summary>
    /// Delete one or more pending changelists (p4 change -d <changeId> per id).
    /// Returns the list of changeIds that were successfully deleted.
    /// </summary>
    public static async Task<IReadOnlyList<string>> DeleteChangesAsync(this PerforceService svc, IReadOnlyList<string> changeIds, CancellationToken cancellationToken = default)
    {
        var outcome = await svc.DeleteChangesDetailedAsync(changeIds, cancellationToken).ConfigureAwait(false);
        return outcome.DeletedChangeIds;
    }

    /// <summary>
    /// Delete one or more pending changelists (p4 change -d <changeId> per id)
    /// and return structured issues for warnings/errors from native output.
    /// </summary>
    public static async Task<DeleteChangesOutcome> DeleteChangesDetailedAsync(this PerforceService svc, IReadOnlyList<string> changeIds, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DeleteChangesDetailedAsync));
        var outcome = new DeleteChangesOutcome();

        if (changeIds == null || changeIds.Count == 0)
            return outcome;

        foreach (var changeId in changeIds)
        {
            if (string.IsNullOrWhiteSpace(changeId)) continue;
            try
            {
                string? output = await svc.RunAsync("change", ["-d", changeId]).ConfigureAwait(false);
                if (null == output)
                {
                    svc.Logger.Error("Failed to delete changelist {ChangeId}", changeId);
                    outcome.Issues.Add(new PerforceIssue(changeId, $"Failed to delete changelist {changeId}.", PerforceIssueSeverity.Error));
                    continue;
                }

                if (output.TryDeserialize(svc.SerializerOptions, out ExceptionRecord? exRecord))
                {
                    if (null == exRecord)
                    {
                        outcome.DeletedChangeIds.Add(changeId);
                        continue;
                    }

                    svc.Logger.Error("Failed to delete changelist {ChangeId}: {Data}", changeId, exRecord.Message);
                    string message = string.IsNullOrWhiteSpace(exRecord.Message)
                        ? $"Failed to delete changelist {changeId}."
                        : exRecord.Message;
                    outcome.Issues.Add(new PerforceIssue(changeId, message, ClassifyDeleteChangeIssueSeverity(message)));
                    continue;
                }

                if (IsLikelyDeleteFailureMessage(output))
                {
                    svc.Logger.Warning("Delete changelist returned non-success output for {ChangeId}: {Data}", changeId, output);
                    outcome.Issues.Add(new PerforceIssue(changeId, output.Trim(), ClassifyDeleteChangeIssueSeverity(output)));
                    continue;
                }

                outcome.DeletedChangeIds.Add(changeId);
            }
            catch (PerforceException pex)
            {
                // Perforce error - classify severity based on message
                svc.Logger.Error(pex, "Failed to delete changelist {ChangeId}: {Message}", changeId, pex.Message);
                outcome.Issues.Add(new PerforceIssue(changeId, pex.Message, ClassifyDeleteChangeIssueSeverity(pex.Message)));
            }
            catch (Exception ex)
            {
                svc.Logger.Error(ex, "Failed to delete changelist {ChangeId}", changeId);
                outcome.Issues.Add(new PerforceIssue(changeId, ex.Message, PerforceIssueSeverity.Error));
            }
        }

        return outcome;
    }

    /// <summary>
    /// Creates a new pending changelist and returns the new changelist id.
    /// </summary>
    public static async Task<string?> CreatePendingChangeAsync(this PerforceService svc, string description, CancellationToken cancellationToken = default)
    {
        var outcome = await svc.CreatePendingChangeDetailedAsync(description, cancellationToken).ConfigureAwait(false);
        return outcome.ChangeId;
    }

    /// <summary>
    /// Creates a new pending changelist and returns structured warnings/errors from native output.
    /// </summary>
    public static async Task<CreatePendingChangeOutcome> CreatePendingChangeDetailedAsync(this PerforceService svc, string description, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(CreatePendingChangeDetailedAsync));
        var outcome = new CreatePendingChangeOutcome();

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
        {
            outcome.Issues.Add(new PerforceIssue(null, "Perforce connection not configured.", PerforceIssueSeverity.Error));
            return outcome;
        }

        string normalizedDescription = "Created by the man in the yellow hat.";
        string updatedSpec = PerforceFormUtilities.BuildPendingChangeForm(svc.User, svc.Client, normalizedDescription);

        IReadOnlyList<JsonElement> result;
        try
        {
            result = await svc.RunWithInputAsync(
                "change",
                ["-i"],
                () => updatedSpec).ConfigureAwait(false);

        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "CreatePendingChangeDetailedAsync failed while submitting changelist spec");
            outcome.Issues.Add(new PerforceIssue(null, ex.Message, PerforceIssueSeverity.Error));
            return outcome;
        }

        if (TryGetCreatedChangeId(result, out string? createdChangeId))
        {
            outcome.ChangeId = createdChangeId;
        }

        if (!string.IsNullOrWhiteSpace(outcome.ChangeId))
        {
            return outcome;
        }

        if (TryGetPerforceMessage(result, out string? perforceMessage))
        {
            outcome.Issues.Add(new PerforceIssue(null, perforceMessage!, PerforceIssueSeverity.Error));
            return outcome;
        }

        IReadOnlyList<ChangeRecord> pendingChanges = await svc.GetPendingChanges().ConfigureAwait(false);
        ChangeRecord? latestChange = pendingChanges.OrderByDescending(c => c.Time).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(latestChange?.Change))
        {
            outcome.ChangeId = latestChange.Change;
            outcome.Issues.Add(new PerforceIssue(
                outcome.ChangeId,
                $"Created changelist {outcome.ChangeId}, but native create response could not be parsed.",
                PerforceIssueSeverity.Warning));
            return outcome;
        }

        outcome.Issues.Add(new PerforceIssue(null, "Failed to create changelist.", PerforceIssueSeverity.Error));
        return outcome;
    }

    /// <summary>
    /// Update the description of a pending changelist.
    /// </summary>
    public static async Task UpdateChangeDescriptionAsync(this PerforceService svc, string changeId, string newDescription, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(UpdateChangeDescriptionAsync));

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
            throw new InvalidOperationException("Perforce connection not configured");

        if (newDescription.Contains('\0'))
            throw new ArgumentException("A changelist description cannot contain a null character.", nameof(newDescription));

        string? changeSpec = await svc.RunRawAsync("change", ["-o", changeId], cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(changeSpec))
            throw new InvalidOperationException($"Failed to get change spec for {changeId}");

        PerforceFormUtilities.PerforceFormDocument form = PerforceFormUtilities.Parse(changeSpec);
        if (!changeSpec.Contains("Description:", StringComparison.Ordinal))
            throw new InvalidOperationException("Could not find Description field in change spec");

        form.SetMultiline("Description", newDescription);
        string updatedSpec = form.ToText();

        PerforceCommandResult result = await svc.RunWithInputDetailedAsync(
            "change",
            ["-i"],
            () => updatedSpec,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
            throw new PerforceException(result.ErrorOutput ?? $"Failed to update description for change {changeId}");

        string? savedSpec = await svc.RunRawAsync("change", ["-o", changeId], cancellationToken).ConfigureAwait(false);
        if (savedSpec == null || !string.Equals(
                NormalizeDescription(PerforceFormUtilities.ReadMultilineField(savedSpec, "Description")),
                NormalizeDescription(newDescription),
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Perforce did not store the complete description for change {changeId}.");
        }

        svc.Logger.Information("Updated description for change {ChangeId}", changeId);

        static string NormalizeDescription(string value) =>
            value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');
    }

    public static async Task<IReadOnlyList<DescribeRecord>> DescribeAsync(this PerforceService svc, IEnumerable<string> changeIds, int numFiles, bool shelfOnly = false, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DescribeAsync));
        List<string> args = ["-s"];
        if (shelfOnly) args.Add("-S");
        args.AddRange(changeIds.Select(id => id.ToString()).ToList());

        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync("describe", args, cancellationToken).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<DescribeRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(DescribeAsync));
    }

    public static async Task<IReadOnlyList<ChangeFileRecord>> ChangeFilesAsync(this PerforceService svc, string changeId, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ChangeFilesAsync));

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
            return [];

        if (IsDefaultChangeId(changeId))
        {
            IReadOnlyList<OpenedFileRecord> openedFiles = await svc.OpenedAsync("default", cancellationToken).ConfigureAwait(false);
            var defaultChangeFiles = new List<ChangeFileRecord>(openedFiles.Count);
            foreach (OpenedFileRecord openedFile in openedFiles)
            {
                defaultChangeFiles.Add(new ChangeFileRecord
                {
                    DepotFile = openedFile.DepotFile,
                    Action = openedFile.Action,
                    Type = openedFile.Type
                });
            }

            return defaultChangeFiles;
        }

        var changeFileRecords = new List<ChangeFileRecord>();
        try
        {
            // TODO: Why are we running this raw with all the manual parsing and what have you?
            var result = await svc.RunRawAsync("change", ["-o", changeId]).ConfigureAwait(false);
            if (null == result) return [];

            bool filesSection = false;
            string[] lines = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                if (line.Trim() == "Files:")
                {
                    filesSection = true;
                    continue;
                }

                if (filesSection && line.Trim().EndsWith(":"))
                {
                    break;
                }

                if (filesSection && !string.IsNullOrWhiteSpace(line))
                {
                    string trimmedLine = line.Trim();
                    int commentIndex = trimmedLine.LastIndexOf('#');

                      if (commentIndex > 0)
                      {
                          string depotFile = trimmedLine.Substring(0, commentIndex).Trim();
                          string actionAndType = trimmedLine.Substring(commentIndex + 1).Trim();
                          string action = actionAndType;
                          string type = string.Empty;
                          int firstSpace = actionAndType.IndexOf(' ');
                          if (firstSpace > 0)
                          {
                              action = actionAndType[..firstSpace].Trim();
                              type = actionAndType[(firstSpace + 1)..].Trim();
                          }

                          changeFileRecords.Add(new ChangeFileRecord
                          {
                              DepotFile = depotFile,
                              Action = action,
                              Type = type
                          });
                      }
                  }
            }

            return changeFileRecords;
        }
        catch (Exception ex)
        {
            svc.Logger.Error("ChangeFilesAsync threw an exception", ex);
            return [];
        }
    }

    private static PerforceIssueSeverity ClassifyDeleteChangeIssueSeverity(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return PerforceIssueSeverity.Error;
        }

        if (message.Contains("shelved files", StringComparison.OrdinalIgnoreCase)
            || message.Contains("must resolve", StringComparison.OrdinalIgnoreCase)
            || message.Contains("can't be deleted", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot be deleted", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Warning;
        }

        return PerforceIssueSeverity.Error;
    }

    private static bool IsLikelyDeleteFailureMessage(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return true;
        }

        if (output.Contains("deleted", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return output.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || output.Contains("cannot", StringComparison.OrdinalIgnoreCase)
            || output.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || output.Contains("error", StringComparison.OrdinalIgnoreCase)
            || output.Contains("shelved", StringComparison.OrdinalIgnoreCase)
            || output.Contains("resolve", StringComparison.OrdinalIgnoreCase)
            || output.Contains("not", StringComparison.OrdinalIgnoreCase);
    }

    private static int NormalizeMaxResults(int maxResults) =>
        maxResults < 1 ? 1 : maxResults;

    private static ChangeRecord BuildFallbackDefaultChangeRecord(PerforceService svc)
    {
        return new ChangeRecord
        {
            Change = "default",
            OldChange = string.Empty,
            User = svc.User ?? string.Empty,
            Client = svc.Client ?? string.Empty,
            Time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Desc = "Default changelist"
        };
    }

    private static bool IsDefaultChangeId(string? changeId) =>
        string.Equals(changeId, "default", StringComparison.OrdinalIgnoreCase);

    private static bool TryGetCreatedChangeId(IReadOnlyList<JsonElement> result, out string? changeId)
    {
        changeId = null;
        if (result.Count == 0)
        {
            return false;
        }

        foreach (JsonElement element in result)
        {
            if (element.ValueKind == JsonValueKind.String
                && element.GetString() is string messageFromString
                && Regex.Match(messageFromString, @"Change (\d+) created") is Match stringMatch)
            {
                changeId = stringMatch.Groups[1].Value;
                return true;
            }

            if (element.ValueKind == JsonValueKind.Object
                && element.TryGetProperty("data", out JsonElement dataElement)
                && dataElement.ValueKind == JsonValueKind.String
                && Regex.Match(dataElement.GetString() ?? string.Empty, @"Change (\d+) created") is Match dataMatch)
            {
                changeId = dataMatch.Groups[1].Value;
                return true;
            }
        }

        return false;
    }

    private static bool TryGetPerforceMessage(IReadOnlyList<JsonElement> result, out string? message)
    {
        message = null;
        if (result.Count == 0)
        {
            return false;
        }

        foreach (JsonElement element in result)
        {
            if (element.ValueKind != JsonValueKind.Object
                || !element.TryGetProperty("message", out JsonElement messageElement)
                || messageElement.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            string? candidate = messageElement.GetString();
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            message = candidate;
            return true;
        }

        return false;
    }
}
