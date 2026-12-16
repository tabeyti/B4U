using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using B4U.Seeding.Services;

namespace B4U.Tests;

public sealed class VerificationEvaluatorTests
{
    [Fact]
    public void Evaluate_ReturnsPassingChecksForHealthySnapshot()
    {
        SeedSettings settings = new SeedSettings
        {
            Verification = new SeedVerificationSettings
            {
                MinimumReplayChanges = 8,
                MinimumDistinctSubmitters = 3,
                MinimumStreamFileCount = 1000,
                MinimumLegacyFileCount = 1200,
                MinimumWorkspaceCount = 3,
                MinimumUserCount = 4,
                MinimumStreamCount = 4,
                MinimumStreamScenarioChanges = 2
            }
        };

        VerificationSnapshot snapshot = new VerificationSnapshot
        {
            StreamDepotExists = true,
            LegacyDepotExists = true,
            StreamFileCount = 1500,
            LegacyFileCount = 1800,
            ReplayChangeCount = 12,
            DistinctSubmitterCount = 4,
            WorkspaceCount = 3,
            UserCount = 4,
            StreamCount = 4,
            StreamTopologyPresent = true,
            StreamScenarioChangeCount = 3,
            StreamFocusFileExists = true,
            LegacyFocusFileExists = true,
            MergePathsResolvable = true
        };

        IReadOnlyList<SeedCheckResult> checks = VerificationEvaluator.Evaluate(settings, snapshot);

        Assert.All(checks, check => Assert.True(check.Success, check.Name));
    }
}
