using B4U.Perforce.Models;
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
            return PerforceService.ParseDiff2Files(result, numContext);
        }
        catch (Exception ex)
        {
            svc.Logger.Error("Diff2Async threw an exception", ex);
            return [];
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
            return PerforceService.ParseDiffFiles(result, numContext);
        }
        catch (Exception ex)
        {
            svc.Logger.Error("DiffAsync threw an exception", ex);
            return [];
        }
    }
}
