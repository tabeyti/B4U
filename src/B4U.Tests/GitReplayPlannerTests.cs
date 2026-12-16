using B4U.Seeding.Configuration;
using B4U.Seeding.Services;

namespace B4U.Tests;

public sealed class GitReplayPlannerTests
{
    [Fact]
    public void BuildReplayPlan_IncludesFirstAndLastCommitWhenSampling()
    {
        SeedSettings settings = new()
        {
            GitSource = new SeedGitSourceSettings
            {
                HistoryMode = SeedHistoryMode.SampledReplay
            },
            Replay = new SeedReplaySettings
            {
                MaxReplayCommitCount = 4,
                CommitSelectionStrategy = SeedCommitSelectionStrategy.EvenSpacing
            }
        };

        GitReplayPlanner planner = new(settings);
        IReadOnlyList<string> commits = ["c1", "c2", "c3", "c4", "c5", "c6", "c7", "c8"];

        IReadOnlyList<string> replayPlan = planner.BuildReplayPlan(commits);

        Assert.Equal(4, replayPlan.Count);
        Assert.Equal("c1", replayPlan[0]);
        Assert.Equal("c8", replayPlan[^1]);
        Assert.True(replayPlan.SequenceEqual(replayPlan.OrderBy(value => Array.IndexOf(commits.ToArray(), value))));
    }

    [Fact]
    public void BuildReplayPlan_UsesContiguousWindowForFastSamplingByDefault()
    {
        SeedSettings settings = new()
        {
            GitSource = new SeedGitSourceSettings
            {
                HistoryMode = SeedHistoryMode.SampledReplay
            },
            Replay = new SeedReplaySettings
            {
                MaxReplayCommitCount = 4
            }
        };

        GitReplayPlanner planner = new(settings);
        IReadOnlyList<string> commits = ["c1", "c2", "c3", "c4", "c5", "c6", "c7", "c8"];

        IReadOnlyList<string> replayPlan = planner.BuildReplayPlan(commits);

        Assert.Equal(["c1", "c2", "c3", "c4"], replayPlan);
    }
}
