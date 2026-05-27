using B4U.Seeding.Configuration;
using B4U.Seeding.Models;

namespace B4U.Seeding.Services;

internal static class VerificationEvaluator
{
    public static IReadOnlyList<SeedCheckResult> Evaluate(SeedSettings settings, VerificationSnapshot snapshot)
    {
        return
        [
            new SeedCheckResult
            {
                Name = "Depots",
                Success = snapshot.StreamDepotExists &&
                          snapshot.LegacyDepotExists,
                Details = $"stream={snapshot.StreamDepotExists}, legacy={snapshot.LegacyDepotExists}"
            },
            new SeedCheckResult
            {
                Name = "Replay",
                Success = snapshot.ReplayChangeCount >= settings.Verification.MinimumReplayChanges &&
                          snapshot.DistinctSubmitterCount >= settings.Verification.MinimumDistinctSubmitters,
                Details = $"changes={snapshot.ReplayChangeCount}, submitters={snapshot.DistinctSubmitterCount}"
            },
            new SeedCheckResult
            {
                Name = "Streams",
                Success = snapshot.StreamTopologyPresent &&
                          snapshot.StreamCount >= settings.Verification.MinimumStreamCount,
                Details = $"count={snapshot.StreamCount}, topology={snapshot.StreamTopologyPresent}"
            },
            new SeedCheckResult
            {
                Name = "StreamScenarioHistory",
                Success = snapshot.StreamScenarioChangeCount >= settings.Verification.MinimumStreamScenarioChanges,
                Details = $"changes={snapshot.StreamScenarioChangeCount}"
            },
            new SeedCheckResult
            {
                Name = "Files",
                Success = snapshot.StreamFileCount >= settings.Verification.MinimumStreamFileCount &&
                          snapshot.LegacyFileCount >= settings.Verification.MinimumLegacyFileCount,
                Details = $"stream={snapshot.StreamFileCount}, legacy={snapshot.LegacyFileCount}"
            },
            new SeedCheckResult
            {
                Name = "FocusFiles",
                Success = snapshot.StreamFocusFileExists &&
                          snapshot.LegacyFocusFileExists,
                Details = $"stream={snapshot.StreamFocusFileExists}, legacy={snapshot.LegacyFocusFileExists}"
            },
            new SeedCheckResult
            {
                Name = "MergePaths",
                Success = snapshot.MergePathsResolvable,
                Details = $"resolvable={snapshot.MergePathsResolvable}"
            },
            new SeedCheckResult
            {
                Name = "Workspaces",
                Success = snapshot.WorkspaceCount >= settings.Verification.MinimumWorkspaceCount,
                Details = $"workspaces={snapshot.WorkspaceCount}"
            },
            new SeedCheckResult
            {
                Name = "Users",
                Success = snapshot.UserCount >= settings.Verification.MinimumUserCount,
                Details = $"users={snapshot.UserCount}"
            }
        ];
    }
}
