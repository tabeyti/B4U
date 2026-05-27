using B4U.Seeding.Configuration;

namespace B4U.Seeding.Services;

internal sealed class GitReplayPlanner
{
    private readonly SeedSettings _settings;

    public GitReplayPlanner(SeedSettings settings)
    {
        _settings = settings;
    }

    public IReadOnlyList<string> BuildReplayPlan(IReadOnlyList<string> candidateCommits)
    {
        if (candidateCommits.Count == 0)
        {
            return [];
        }

        if (_settings.GitSource.HistoryMode == SeedHistoryMode.FullReplay || candidateCommits.Count <= _settings.Replay.MaxReplayCommitCount)
        {
            return candidateCommits;
        }

        int targetCount = _settings.Replay.MaxReplayCommitCount;
        if (targetCount <= 1)
        {
            return [candidateCommits[0]];
        }

        if (_settings.Replay.CommitSelectionStrategy == SeedCommitSelectionStrategy.ContiguousFromStart)
        {
            return candidateCommits.Take(targetCount).ToList();
        }

        var indexes = new SortedSet<int> { 0, candidateCommits.Count - 1 };
        double lastIndex = candidateCommits.Count - 1;
        for (int i = 1; i < targetCount - 1; i++)
        {
            int index = (int)Math.Round(i * lastIndex / (targetCount - 1), MidpointRounding.AwayFromZero);
            indexes.Add(Math.Clamp(index, 0, candidateCommits.Count - 1));
        }

        var results = new List<string>(indexes.Count);
        foreach (int index in indexes)
        {
            results.Add(candidateCommits[index]);
        }

        return results;
    }
}
