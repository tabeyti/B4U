using B4U.Core.Extensions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Shelving-related Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<ShelveRecord>> ShelveAsync(
        this PerforceService svc,
        string changeId,
        IReadOnlyList<string> paths,
        bool promoteShelf = false,
        bool leaveUnchanged = false,
        CancellationToken cancellationToken = default)
    {
        ShelveFilesOutcome outcome = await svc.ShelveDetailedAsync(
            changeId,
            paths,
            promoteShelf,
            leaveUnchanged,
            cancellationToken).ConfigureAwait(false);
        return outcome.ShelvedFiles;
    }

    public static async Task<ShelveFilesOutcome> ShelveDetailedAsync(
        this PerforceService svc,
        string changeId,
        IReadOnlyList<string> paths,
        bool promoteShelf = false,
        bool leaveUnchanged = false,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ShelveDetailedAsync));
        var outcome = new ShelveFilesOutcome();

        if (string.IsNullOrWhiteSpace(changeId))
        {
            outcome.Issues.Add(new PerforceIssue(null, "No changelist provided.", PerforceIssueSeverity.Error));
            return outcome;
        }

        if (paths == null || paths.Count == 0)
        {
            return outcome;
        }

        var args = new List<string> { "-f", "-Af" };
        if (promoteShelf)
        {
            args.Add("-p");
        }

        if (leaveUnchanged)
        {
            args.Add("-a");
            args.Add("leaveunchanged");
        }

        args.Add("-c");
        args.Add(changeId);
        args.AddRange(paths);

        try
        {
            string? output = await svc.RunAsync("shelve", args.ToArray()).ConfigureAwait(false);
            if (output == null)
            {
                outcome.Issues.Add(new PerforceIssue(changeId, "No response from Perforce.", PerforceIssueSeverity.Error));
                return outcome;
            }

            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.TryDeserialize(svc.SerializerOptions, out ShelveRecord? record) && record != null)
                {
                    outcome.ShelvedFiles.Add(record);
                    continue;
                }

                if (IsLikelyShelveFailureMessage(line))
                {
                    outcome.Issues.Add(new PerforceIssue(changeId, line.Trim(), ClassifyShelveIssueSeverity(line)));
                }
            }
        }
        catch (PerforceException pex)
        {
            svc.Logger.Error(pex, "Failed to shelve files for CL {ChangeId}: {Message}", changeId, pex.Message);
            outcome.Issues.Add(new PerforceIssue(changeId, pex.Message, ClassifyShelveIssueSeverity(pex.Message)));
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to shelve files for CL {ChangeId}", changeId);
            outcome.Issues.Add(new PerforceIssue(changeId, ex.Message, PerforceIssueSeverity.Error));
        }

        return outcome;
    }

    public static async Task<IReadOnlyList<UnshelveRecord>> UnshelveAsync(this PerforceService svc, string sourceChangeId, string targetChangeId, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(UnshelveAsync));
        var results = new List<UnshelveRecord>();

        if (paths == null || paths.Count == 0)
            return results;

        var args = new List<string> { "-s", sourceChangeId, "-c", targetChangeId, "-Af" };
        args.AddRange(paths);

        string? output = await svc.RunAsync("unshelve", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<UnshelveRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(UnshelveAsync));
    }

    /// <summary>
    /// Delete all shelved files from a changelist.
    /// </summary>
    public static async Task<IReadOnlyList<ShelveRecord>> DeleteAllShelvedFilesAsync(this PerforceService svc, string changeId, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DeleteAllShelvedFilesAsync));
        var results = new List<ShelveRecord>();

        if (string.IsNullOrWhiteSpace(changeId))
        {
            return results;
        }

        string? output = await svc.RunAsync("shelve", ["-d", "-c", changeId]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.TryDeserialize(svc.SerializerOptions, out ShelveRecord? record) && record != null)
                {
                    results.Add(record);
                    continue;
                }

                if (line.TryDeserialize(svc.SerializerOptions, out ExceptionRecord? exRecord) && exRecord != null)
                {
                    svc.Logger.Warning(
                        "DeleteAllShelvedFilesAsync returned native message for CL {ChangeId}: {Message}",
                        changeId,
                        exRecord.Message);
                }
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to parse shelve delete-all output for CL {ChangeId}", changeId);
        }

        return results;
    }

    /// <summary>
    /// Delete shelved files from a changelist.
    /// </summary>
    public static async Task<IReadOnlyList<ShelveRecord>> DeleteShelvedFilesAsync(this PerforceService svc, string changeId, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        DeleteShelvedFilesOutcome outcome = await svc.DeleteShelvedFilesDetailedAsync(changeId, paths, cancellationToken).ConfigureAwait(false);
        return outcome.DeletedFiles;
    }

    /// <summary>
    /// Delete shelved files from a changelist and return structured warnings/errors from native output.
    /// </summary>
    public static async Task<DeleteShelvedFilesOutcome> DeleteShelvedFilesDetailedAsync(this PerforceService svc, string changeId, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DeleteShelvedFilesDetailedAsync));
        var outcome = new DeleteShelvedFilesOutcome();

        if (string.IsNullOrWhiteSpace(changeId))
        {
            outcome.Issues.Add(new PerforceIssue(null, "No changelist provided.", PerforceIssueSeverity.Error));
            return outcome;
        }

        if (paths.Count == 0)
        {
            return outcome;
        }

        var args = new List<string> { "-d", "-c", changeId };
        args.AddRange(paths);

        try
        {
            string? output = await svc.RunAsync("shelve", args.ToArray()).ConfigureAwait(false);
            if (null == output)
            {
                outcome.Issues.Add(new PerforceIssue(changeId, "No response from Perforce.", PerforceIssueSeverity.Error));
                return outcome;
            }

            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.TryDeserialize(svc.SerializerOptions, out ShelveRecord? record) && record != null && record.Change == changeId)
                {
                    outcome.DeletedFiles.Add(record);
                    continue;
                }

                if (IsLikelyDeleteShelvedFailureMessage(line))
                {
                    outcome.Issues.Add(new PerforceIssue(changeId, line.Trim(), ClassifyDeleteShelvedFilesIssueSeverity(line)));
                }
            }
        }
        catch (PerforceException pex)
        {
            svc.Logger.Error(pex, "Failed to delete shelved files for CL {ChangeId}: {Message}", changeId, pex.Message);
            outcome.Issues.Add(new PerforceIssue(changeId, pex.Message, ClassifyDeleteShelvedFilesIssueSeverity(pex.Message)));
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to delete shelved files for CL {ChangeId}", changeId);
            outcome.Issues.Add(new PerforceIssue(changeId, ex.Message, PerforceIssueSeverity.Error));
        }

        return outcome;
    }

    public static async Task<IReadOnlyList<FilesFileRecord>> FilesShelvedInChangeAsync(this PerforceService svc, string changeId, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FilesShelvedInChangeAsync));
        var results = new List<FilesFileRecord>();

        string? output = await svc.RunAsync("files", [$"@={changeId}"]).ConfigureAwait(false);
        if (null == output || output.Contains("no file(s) at that changelist number")) return [];
        return PerforceJsonRecordParser.ParseRecords<FilesFileRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(FilesShelvedInChangeAsync));
    }

    /// <summary>
    /// Gets the shelved files for a specific changelist.
    /// </summary>
    public static async Task<IReadOnlyList<DescribeFile>> DescribeShelvedFilesAsync(
        this PerforceService svc,
        string changeId,
        CancellationToken cancellationToken = default)
    {
        var describeRecords = await svc.DescribeAsync([changeId], numFiles: 0, shelfOnly: true, cancellationToken);
        if (describeRecords.Count == 0)
        {
            return [];
        }

        return describeRecords[0].Files;
    }

    private static PerforceIssueSeverity ClassifyDeleteShelvedFilesIssueSeverity(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return PerforceIssueSeverity.Error;
        }

        if (message.Contains("no such file", StringComparison.OrdinalIgnoreCase)
            || message.Contains("no shelved files", StringComparison.OrdinalIgnoreCase)
            || message.Contains("not opened on this client", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Warning;
        }

        if (message.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot", StringComparison.OrdinalIgnoreCase)
            || message.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("invalid", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Error;
        }

        return PerforceIssueSeverity.Warning;
    }

    private static PerforceIssueSeverity ClassifyShelveIssueSeverity(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return PerforceIssueSeverity.Error;
        }

        if (message.Contains("must resolve", StringComparison.OrdinalIgnoreCase)
            || message.Contains("already shelved", StringComparison.OrdinalIgnoreCase)
            || message.Contains("no file(s) to shelve", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Warning;
        }

        if (message.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot", StringComparison.OrdinalIgnoreCase)
            || message.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("invalid", StringComparison.OrdinalIgnoreCase))
        {
            return PerforceIssueSeverity.Error;
        }

        return PerforceIssueSeverity.Warning;
    }

    private static bool IsLikelyDeleteShelvedFailureMessage(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return false;
        }

        if (output.Contains("shelved", StringComparison.OrdinalIgnoreCase)
            && output.Contains("deleted", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return output.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || output.Contains("cannot", StringComparison.OrdinalIgnoreCase)
            || output.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || output.Contains("error", StringComparison.OrdinalIgnoreCase)
            || output.Contains("invalid", StringComparison.OrdinalIgnoreCase)
            || output.Contains("not", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLikelyShelveFailureMessage(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return false;
        }

        if (output.Contains("shelved", StringComparison.OrdinalIgnoreCase)
            && !output.Contains("failed", StringComparison.OrdinalIgnoreCase)
            && !output.Contains("validation failed", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return output.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || output.Contains("cannot", StringComparison.OrdinalIgnoreCase)
            || output.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || output.Contains("error", StringComparison.OrdinalIgnoreCase)
            || output.Contains("invalid", StringComparison.OrdinalIgnoreCase)
            || output.Contains("not", StringComparison.OrdinalIgnoreCase)
            || output.Contains("must", StringComparison.OrdinalIgnoreCase);
    }
}
