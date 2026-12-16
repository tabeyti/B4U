using B4U.Services.Base;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class SwarmReviewListingFunctionalTests
{
    [Fact]
    public async Task NeedsMyReview_ReturnsReviewAssignedToCurrentReviewer()
    {
        if (!SwarmFunctionalTestEnvironment.TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        if (string.IsNullOrWhiteSpace(environment!.ReviewerUser) || string.IsNullOrWhiteSpace(environment.ReviewerClient))
        {
            Console.WriteLine("SKIP: Set B4U_SWARM_TEST_REVIEWER_USER and B4U_SWARM_TEST_REVIEWER_CLIENT.");
            return;
        }

        Perforce.PerforceService authorPerforce = await environment.CreateAuthorPerforceServiceAsync();
        SwarmServiceContext authorContext = await environment.CreateSwarmContextAsync(authorPerforce);
        (SwarmReviewFixture? fixture, string? fixtureReason) = await SwarmReviewFixture.TryCreateAsync(environment, authorContext, environment.ReviewerUser);
        await using SwarmReviewFixture? disposableFixture = fixture;
        if (fixture == null)
        {
            Console.WriteLine($"SKIP: {fixtureReason}");
            return;
        }

        Perforce.PerforceService? reviewerPerforce = await environment.CreateReviewerPerforceServiceAsync();
        if (reviewerPerforce == null)
        {
            Console.WriteLine("SKIP: Could not create reviewer Perforce service.");
            return;
        }

        SwarmServiceContext reviewerContext;
        try
        {
            reviewerContext = await environment.CreateSwarmContextAsync(reviewerPerforce);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"SKIP: Could not authenticate reviewer context: {ex.Message}");
            return;
        }

        IReadOnlyList<Models.CodeReview.CodeReviewSummary> reviewerResults =
            await reviewerContext.CodeReviewService.ListReviewsAsync(CodeReviewListFilter.NeedsMyReview);
        IReadOnlyList<Models.CodeReview.CodeReviewSummary> authorResults =
            await authorContext.CodeReviewService.ListReviewsAsync(CodeReviewListFilter.NeedsMyReview);

        Assert.Contains(reviewerResults, review => review.ReviewId == fixture.ReviewId);
        Assert.DoesNotContain(authorResults, review => review.ReviewId == fixture.ReviewId);

        IReadOnlyList<Models.CodeReview.CodeReviewSummary> secondRefreshResults =
            await reviewerContext.CodeReviewService.ListReviewsAsync(CodeReviewListFilter.NeedsMyReview);
        Assert.Contains(secondRefreshResults, review => review.ReviewId == fixture.ReviewId);
    }
}
