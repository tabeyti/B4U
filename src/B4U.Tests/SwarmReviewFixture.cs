using B4U.Models.Swarm;
using B4U.Perforce;
using B4U.Perforce.Records;

namespace B4U.Tests;

internal sealed class SwarmReviewFixture : IAsyncDisposable
{
    private readonly SwarmFunctionalTestEnvironment _environment;
    private readonly SwarmServiceContext _authorContext;
    private readonly string _description;
    private readonly string _localPath;
    private readonly string _changeId;

    private SwarmReviewFixture(
        SwarmFunctionalTestEnvironment environment,
        SwarmServiceContext authorContext,
        string description,
        string localPath,
        string changeId,
        string depotPath,
        int reviewId)
    {
        _environment = environment;
        _authorContext = authorContext;
        _description = description;
        _localPath = localPath;
        _changeId = changeId;
        DepotPath = depotPath;
        ReviewId = reviewId;
    }

    public int ReviewId { get; }
    public string ChangeId => _changeId;
    public string DepotPath { get; }

    public static async Task<(SwarmReviewFixture? Fixture, string? Reason)> TryCreateAsync(
        SwarmFunctionalTestEnvironment environment,
        SwarmServiceContext authorContext,
        string? reviewerUser)
    {
        string? reason = null;

        string? clientRoot = await FunctionalTestEnvironment.ReadClientRootAsync(authorContext.PerforceService).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(clientRoot) || !Directory.Exists(clientRoot))
        {
            reason = "p4 info did not expose an existing Client root.";
            return (null, reason);
        }

        string scratchDirectory = Path.Combine(clientRoot, "b4u-swarm-functional");
        Directory.CreateDirectory(scratchDirectory);
        string fileName = $"swarm-review-{Guid.NewGuid():N}.txt";
        string localPath = Path.Combine(scratchDirectory, fileName);
        string description = $"B4U Swarm functional review fixture {DateTimeOffset.UtcNow:O}";
        await File.WriteAllTextAsync(localPath, description, TestContext.Current.CancellationToken).ConfigureAwait(false);

        string? changeId = await authorContext.PerforceService.CreatePendingChangeAsync(
            "B4U Swarm functional review fixture",
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(changeId))
        {
            reason = "Could not create a pending changelist for Swarm fixture.";
            return (null, reason);
        }

        string nonNullChangeId = changeId;
        string? addOutput = await authorContext.PerforceService.RunRawAsync("add", ["-c", nonNullChangeId, localPath]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(addOutput))
        {
            reason = "Could not add fixture file to pending changelist.";
            return (null, reason);
        }

        IReadOnlyList<ShelveRecord> shelved = await authorContext.PerforceService.ShelveAsync(
            changeId,
            [localPath],
            cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(false);

        ShelveRecord? shelvedFile = shelved.FirstOrDefault();
        if (shelvedFile == null || string.IsNullOrWhiteSpace(shelvedFile.DepotFile))
        {
            reason = "Could not shelve fixture file for Swarm review.";
            return (null, reason);
        }

        SwarmReview? review = await authorContext.SwarmService.CreateReviewAsync(
            changeId,
            description,
            reviewers: string.IsNullOrWhiteSpace(reviewerUser) ? null : [reviewerUser]).ConfigureAwait(false);
        if (review == null)
        {
            reason = "Could not create Swarm review from fixture changelist.";
            return (null, reason);
        }

        if (!string.IsNullOrWhiteSpace(reviewerUser))
        {
            _ = await authorContext.SwarmService.AddReviewersAsync(review.Id, [reviewerUser], required: false).ConfigureAwait(false);
        }

        return (new SwarmReviewFixture(
            environment,
            authorContext,
            description,
            localPath,
            nonNullChangeId,
            shelvedFile.DepotFile,
            review.Id), null);
    }

    public async ValueTask DisposeAsync()
    {
        if (_environment.KeepReviews)
        {
            return;
        }

        try
        {
            _ = await _authorContext.SwarmService.ArchiveReviewAsync(ReviewId).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort cleanup only.
        }

        try
        {
            _ = await _authorContext.PerforceService.DeleteShelvedFilesAsync(
                _changeId,
                [DepotPath],
                TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort cleanup only.
        }

        try
        {
            _ = await _authorContext.PerforceService.RunRawAsync("revert", ["-c", _changeId, _localPath]).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort cleanup only.
        }

        try
        {
            _ = await _authorContext.PerforceService.DeleteChangesDetailedAsync(
                [_changeId],
                TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort cleanup only.
        }

        try
        {
            if (File.Exists(_localPath))
            {
                File.Delete(_localPath);
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}
