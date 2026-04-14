using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Core.Extensions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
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
        var results = new List<ChangeRecord>();
        int normalizedMaxResults = NormalizeMaxResults(maxResults);

        string? output = await svc.RunAsync("changes",
            ["-s", "submitted", "-l", "-m", normalizedMaxResults.ToString(), "-t", path]).ConfigureAwait(false);
        if (null == output) return [];
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<ChangeRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing change records");
            return [];
        }
        return results;
    }

    public static async Task<IReadOnlyList<ChangeRecord>> GetRecentChangesByUser(
        this PerforceService svc,
        string user,
        int maxResults = 1000,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetRecentChangesByUser));
        var results = new List<ChangeRecord>();
        int normalizedMaxResults = NormalizeMaxResults(maxResults);

        if (string.IsNullOrWhiteSpace(user))
        {
            return results;
        }

        string? output = await svc.RunAsync(
            "changes",
            ["-s", "submitted", "-l", "-m", normalizedMaxResults.ToString(), "-t", "-u", user]).ConfigureAwait(false);
        if (null == output) return [];
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<ChangeRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing user change records for {User}", user);
            return [];
        }

        return results;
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
        var results = new List<ChangeRecord>();

        if (string.IsNullOrWhiteSpace(user))
        {
            return results;
        }

        string? output = await svc.RunAsync("changes", ["-s", "pending", "-l", "-u", user]).ConfigureAwait(false);
        if (null == output) return [];
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<ChangeRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing change records");
            return [];
        }
        return results;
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
        var results = new List<ChangeRecord>();

        string? output = await svc.RunAsync("changes", ["-l", $"{path}"]).ConfigureAwait(false);
        if (null == output) return [];
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<ChangeRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing change records");
            return [];
        }
        return results;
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

        string normalizedDescription = (description ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        string[] descriptionLines = normalizedDescription.Split('\n', StringSplitOptions.None);

        var specBuilder = new StringBuilder();
        specBuilder.AppendLine("Change: new");
        specBuilder.AppendLine($"Client: {svc.Client}");
        specBuilder.AppendLine($"User: {svc.User}");
        specBuilder.AppendLine("Status: new");
        specBuilder.AppendLine("Description:");
        foreach (string descLine in descriptionLines)
        {
            specBuilder.AppendLine($"\t{descLine.TrimEnd('\r')}");
        }

        specBuilder.AppendLine();
        specBuilder.AppendLine("Files:");
        specBuilder.AppendLine();

        string updatedSpec = specBuilder.ToString();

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

        if (result.First().ValueKind == JsonValueKind.String && 
            result.First().GetString() is string message &&
            Regex.Match(message, @"Change (\d+) created") is Match match)
        {
            outcome.ChangeId = match.Groups[1].Value;
        }

        if (!string.IsNullOrWhiteSpace(outcome.ChangeId))
        {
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

        // Get the current change spec
        string? changeSpec = await svc.RunRawAsync("change", ["-o", changeId]).ConfigureAwait(false);
        if (string.IsNullOrEmpty(changeSpec))
            throw new InvalidOperationException($"Failed to get change spec for {changeId}");

        // Parse and update the description in the spec
        // The spec format has "Description:" followed by indented lines (tab-prefixed)
        var lines = changeSpec.Split('\n').ToList();
        var newLines = new List<string>();
        bool inDescription = false;
        bool descriptionWritten = false;

        foreach (var line in lines)
        {
            // Clean up carriage returns
            var cleanLine = line.TrimEnd('\r');
            
            if (cleanLine.StartsWith("Description:"))
            {
                inDescription = true;
                newLines.Add("Description:");
                // Add the new description with proper indentation (tab prefix)
                // Each line must be tab-indented, and empty lines in description should also be tab-indented
                foreach (var descLine in newDescription.Split('\n'))
                {
                    var trimmedDescLine = descLine.TrimEnd('\r');
                    // Always add tab prefix, even for empty lines within description
                    newLines.Add("\t" + trimmedDescLine);
                }
                // Add empty line to separate from next section
                newLines.Add("");
                descriptionWritten = true;
                continue;
            }

            // Skip old description lines (they start with tab when in description section)
            if (inDescription)
            {
                // Description lines are tab-indented; a non-indented line starts a new section
                if (cleanLine.StartsWith("\t"))
                {
                    continue; // Skip old description content
                }
                else if (string.IsNullOrWhiteSpace(cleanLine))
                {
                    continue; // Skip blank lines within old description
                }
                else
                {
                    inDescription = false; // End of description section, this line is a new section header
                }
            }

            newLines.Add(cleanLine);
        }

        if (!descriptionWritten)
            throw new InvalidOperationException("Could not find Description field in change spec");

        var updatedSpec = string.Join("\n", newLines);
        
        svc.Logger.Debug("Submitting updated change spec:\n{Spec}", updatedSpec);

        // Submit the updated spec using p4 change -i
        var result = await svc.RunWithInputAsync(
            "change",
            ["-i"],
            () => updatedSpec).ConfigureAwait(false);

        svc.Logger.Information("Updated description for change {ChangeId}", changeId);
    }

    public static async Task<IReadOnlyList<DescribeRecord>> DescribeAsync(this PerforceService svc, IEnumerable<string> changeIds, int numFiles, bool shelfOnly = false, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DescribeAsync));
        var results = new List<DescribeRecord>();

        List<string> args = ["-s"];
        if (shelfOnly) args.Add("-S");
        args.AddRange(changeIds.Select(id => id.ToString()).ToList());

        string? output = await svc.RunAsync("describe", args.ToArray()).ConfigureAwait(false);
        if (null == output) return [];
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<DescribeRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing change records");
            return [];
        }
        return results;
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

    private static PerforceIssueSeverity ClassifyCreatePendingChangeIssueSeverity(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return PerforceIssueSeverity.Error;
        }

        if (Regex.IsMatch(message, @"\b[Cc]hange\s+\d+\s+created\b"))
        {
            return PerforceIssueSeverity.Info;
        }

        if (message.Contains("warning", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Warning;
        }

        if (message.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot", StringComparison.OrdinalIgnoreCase)
            || message.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("invalid", StringComparison.OrdinalIgnoreCase)
            || message.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Error;
        }

        return PerforceIssueSeverity.Warning;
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
}
