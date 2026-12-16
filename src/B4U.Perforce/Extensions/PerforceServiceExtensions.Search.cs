using B4U.Perforce.Models;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Search-oriented Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Searches changelists with a normalized low-level request.
    /// </summary>
    /// <param name="svc">The Perforce service.</param>
    /// <param name="request">The changelist search request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matching change records.</returns>
    public static async Task<IReadOnlyList<ChangeRecord>> SearchChangesAsync(
        this PerforceService svc,
        ChangeSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SearchChangesAsync));

        if (request.ExactChangeIds.Count > 0)
        {
            var exactResults = new List<ChangeRecord>(request.ExactChangeIds.Count);
            foreach (string changeId in request.ExactChangeIds)
            {
                if (string.IsNullOrWhiteSpace(changeId))
                {
                    continue;
                }

                ChangeSearchRequest exactRequest = request with
                {
                    ExactChangeIds = [],
                    FileSpec = BuildExactChangeFileSpec(request.FileSpec, changeId.Trim()),
                    MaxResults = 1,
                    Status = null
                };
                IReadOnlyList<string> exactArgs = BuildSearchChangesArgs(exactRequest);
                string? exactOutput = await svc.RunAsync("changes", exactArgs.ToArray()).ConfigureAwait(false);
                IReadOnlyList<ChangeRecord> parsed = PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
                    exactOutput,
                    svc.SerializerOptions,
                    svc.Logger,
                    nameof(SearchChangesAsync));
                exactResults.AddRange(parsed.Where(record => string.Equals(record.Change, changeId.Trim(), StringComparison.Ordinal)));
            }

            return exactResults;
        }

        IReadOnlyList<string> args = BuildSearchChangesArgs(request);
        string? output = await svc.RunAsync("changes", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(SearchChangesAsync));
    }

    /// <summary>
    /// Builds <c>p4 changes</c> arguments for a changelist search request.
    /// </summary>
    /// <param name="request">The changelist search request.</param>
    /// <returns>Command arguments.</returns>
    public static IReadOnlyList<string> BuildSearchChangesArgs(ChangeSearchRequest request)
    {
        var args = new List<string>();
        AddDescriptionArgs(args, request);

        if (request.ExactChangeIds.Count > 0)
        {
            string firstChangeId = request.ExactChangeIds.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id))?.Trim() ?? string.Empty;
            args.Add("-m");
            args.Add("1");
            if (request.IncludeTime)
            {
                args.Add("-t");
            }

            args.Add(BuildExactChangeFileSpec(request.FileSpec, firstChangeId));
            return args;
        }

        args.Add("-m");
        args.Add(Math.Clamp(request.MaxResults, 1, 5000).ToString());

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            args.Add("-s");
            args.Add(request.Status.Trim());
        }

        if (!string.IsNullOrWhiteSpace(request.User))
        {
            args.Add("-u");
            args.Add(request.User.Trim());
        }

        if (!string.IsNullOrWhiteSpace(request.Client))
        {
            args.Add("-c");
            args.Add(request.Client.Trim());
        }

        if (request.IncludeIntegratedChanges)
        {
            args.Add("-i");
        }

        if (request.IncludeTime)
        {
            args.Add("-t");
        }

        args.Add(string.IsNullOrWhiteSpace(request.FileSpec) ? "//..." : request.FileSpec);
        return args;
    }

    private static void AddDescriptionArgs(List<string> args, ChangeSearchRequest request)
    {
        if (request.FullDescriptions)
        {
            args.Add("-l");
            return;
        }

        if (request.PreviewDescriptions)
        {
            args.Add("-L");
        }
    }

    private static bool IsDepotWide(string filespec) =>
        string.IsNullOrWhiteSpace(filespec)
        || string.Equals(filespec, "//...", StringComparison.Ordinal)
        || filespec.StartsWith("//...@", StringComparison.Ordinal);

    private static string BuildExactChangeFileSpec(string? fileSpec, string changeId)
    {
        string baseSpec = string.IsNullOrWhiteSpace(fileSpec) ? "//..." : fileSpec;
        int revisionIndex = baseSpec.IndexOf('@', StringComparison.Ordinal);
        if (revisionIndex >= 0)
        {
            baseSpec = baseSpec[..revisionIndex];
        }

        return $"{baseSpec}@={changeId}";
    }
}
