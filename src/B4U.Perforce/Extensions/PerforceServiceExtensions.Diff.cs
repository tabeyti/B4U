using B4U.Perforce.Models;
using B4U.Perforce.Parsing;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Diff-related Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<FileDiff>> Diff2Async(this PerforceService svc, string file1, string file2, int numContext = 5, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(Diff2Async));

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
            return [];

        try
        {
            var result = await svc.RunRawAsync("diff2", [$"-du{numContext}", "-dl", file1, file2]).ConfigureAwait(false);
            if (result == null) return [];
            return PerforceDiffParser.ParseDiff2Files(result, numContext);
        }
        catch (Exception ex)
        {
            svc.Logger.Error("Diff2Async threw an exception", ex);
            return [];
        }
    }

    /// <summary>
    /// Runs <c>p4 diff2 -b branchSpec</c> to compare all files mapped by the branch spec.
    /// Returns one <see cref="FileDiff"/> per file that differs (identical files are skipped).
    /// </summary>
    public static async Task<IReadOnlyList<FileDiff>> Diff2WithBranchAsync(this PerforceService svc, string branchSpec, bool reverse = false, int numContext = 5, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(Diff2WithBranchAsync));

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
            return [];

        try
        {
            var args = new List<string> { $"-du{numContext}", "-dl", "-b", branchSpec };
            if (reverse)
            {
                args.Add("-r");
            }

            var result = await svc.RunRawAsync("diff2", args.ToArray()).ConfigureAwait(false);
            if (result == null) return [];
            return PerforceDiffParser.ParseDiff2Files(result, numContext);
        }
        catch (Exception ex)
        {
            svc.Logger.Error("Diff2WithBranchAsync threw an exception", ex);
            return [];
        }
    }

    /// <summary>
    /// Runs <c>p4 diff2 -q -b branchSpec</c> (summary mode) to list all files mapped by the branch spec
    /// with their diff status (content, identical, left-only, right-only, types).
    /// Returns the raw summary output for parsing.
    /// </summary>
    public static async Task<string?> Diff2BranchSummaryAsync(this PerforceService svc, string branchSpec, bool reverse = false, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(Diff2BranchSummaryAsync));

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
            return null;

        try
        {
            var args = new List<string> { "-q", "-b", branchSpec };
            if (reverse)
            {
                args.Add("-r");
            }

            return await svc.RunRawAsync("diff2", args.ToArray()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            svc.Logger.Error("Diff2BranchSummaryAsync threw an exception", ex);
            return null;
        }
    }

    public static async Task<IReadOnlyList<FileDiff>> DiffAsync(this PerforceService svc, string file, int numContext = 5, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DiffAsync));

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
            return [];

        try
        {
            var result = await svc.RunRawAsync("diff", [$"-du{numContext}", "-dl", file]).ConfigureAwait(false);
            if (result == null) return [];
            return PerforceDiffParser.ParseDiffFiles(result, numContext);
        }
        catch (Exception ex)
        {
            svc.Logger.Error("DiffAsync threw an exception", ex);
            return [];
        }
    }
}
