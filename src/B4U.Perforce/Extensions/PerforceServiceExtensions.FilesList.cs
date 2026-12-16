using System.Text.RegularExpressions;
using B4U.Perforce.Models;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// File listing Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Searches depot file metadata with a server-side result limit.
    /// </summary>
    public static async Task<IReadOnlyList<FilesFileRecord>> SearchFilesAsync(
        this PerforceService svc,
        FileSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SearchFilesAsync));
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<string> args = BuildSearchFilesArgs(request);
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc
            .RunRecordsAsync("files", args.ToArray())
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return PerforceJsonRecordParser.ParseRecords<FilesFileRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(SearchFilesAsync));
    }

    /// <summary>
    /// Builds <c>p4 files</c> arguments for a bounded file search.
    /// </summary>
    public static IReadOnlyList<string> BuildSearchFilesArgs(FileSearchRequest request)
    {
        var args = new List<string>();
        if (!request.IncludeDeleted)
        {
            args.Add("-e");
        }

        if (request.IgnoreCase)
        {
            args.Add("-i");
        }

        args.Add("-m");
        args.Add(Math.Clamp(request.MaxResults, 1, 5000).ToString());
        args.Add(request.FileSpec);
        return args;
    }

    /// <summary>
    /// Finds file revisions matching server-side path patterns in exact changelists.
    /// </summary>
    /// <param name="svc">The Perforce service.</param>
    /// <param name="request">The exact-changelist filespec request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matching file metadata grouped by the change field on each record.</returns>
    public static async Task<IReadOnlyList<FilesFileRecord>> SearchChangedFilesAsync(
        this PerforceService svc,
        ChangedFileSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SearchChangedFilesAsync));
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<string> args = BuildSearchChangedFilesArgs(request);
        if (args.Count == 0 || (request.IgnoreCase && args.Count == 1))
        {
            return [];
        }

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc
            .RunRecordsAsync("files", args, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return PerforceJsonRecordParser.ParseRecords<FilesFileRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(SearchChangedFilesAsync));
    }

    /// <summary>
    /// Builds <c>p4 files</c> arguments for exact-changelist pathname matching.
    /// </summary>
    /// <param name="request">The normalized changed-file request.</param>
    /// <returns>Arguments for one batched <c>p4 files</c> command.</returns>
    public static IReadOnlyList<string> BuildSearchChangedFilesArgs(ChangedFileSearchRequest request)
    {
        var args = new List<string>(request.FileSpecs.Count + 1);
        if (request.IgnoreCase)
        {
            args.Add("-i");
        }

        foreach (string fileSpec in request.FileSpecs)
        {
            if (!string.IsNullOrWhiteSpace(fileSpec))
            {
                args.Add(fileSpec.Trim());
            }
        }

        return args;
    }

    public static async Task<IReadOnlyList<FilesFileRecord>> FilesAsync(this PerforceService svc, string pathSpec, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FilesAsync));
        var results = new List<FilesFileRecord>();

        if (string.IsNullOrWhiteSpace(pathSpec))
        {
            return results;
        }

        string? output = await svc.RunRawAsync("files", [pathSpec]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            Match match = Regex.Match(
                line.Trim(),
                @"^(?<depot>//.+)#(?<rev>\d+)\s+-\s+(?<action>\w+)\s+change\s+(?<change>\d+)\s+\((?<type>[^)]+)\)$",
                RegexOptions.IgnoreCase);

            if (!match.Success)
            {
                continue;
            }

            results.Add(new FilesFileRecord
            {
                DepotFile = match.Groups["depot"].Value,
                Rev = match.Groups["rev"].Value,
                Action = match.Groups["action"].Value,
                Change = match.Groups["change"].Value,
                Type = match.Groups["type"].Value
            });
        }

        return results;
    }
}
