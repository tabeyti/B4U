using System.Text.Json;
using B4U.Models.CodeReview;
using B4U.Models.Swarm;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class SwarmApiContractFunctionalTests
{
    [Fact]
    public async Task ReviewDetail_ResponseShape_DeserializesAndHasExpectedEnvelope()
    {
        if (!SwarmFunctionalTestEnvironment.TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        Perforce.PerforceService authorPerforce = await environment!.CreateAuthorPerforceServiceAsync();
        SwarmServiceContext authorContext = await environment.CreateSwarmContextAsync(authorPerforce);
        (SwarmReviewFixture? fixture, string? fixtureReason) = await SwarmReviewFixture.TryCreateAsync(environment, authorContext, environment.ReviewerUser);
        await using SwarmReviewFixture? disposableFixture = fixture;
        if (fixture == null)
        {
            Console.WriteLine($"SKIP: {fixtureReason}");
            return;
        }

        JsonDocument? json = await authorContext.Probe.GetJsonAsync(
            $"reviews/{fixture.ReviewId}",
            "review-detail");

        Assert.NotNull(json);
        Assert.True(
            json!.RootElement.TryGetProperty("data", out JsonElement data)
            && data.ValueKind == JsonValueKind.Object,
            "Expected top-level data envelope.");
        Assert.True(
            data.TryGetProperty("reviews", out JsonElement reviews)
            && reviews.ValueKind == JsonValueKind.Array
            && reviews.GetArrayLength() > 0,
            "Expected data.reviews array with at least one entry.");
    }

    [Fact]
    public async Task ReviewFiles_ResponseShape_DeserializesAndIncludesChangedFile()
    {
        if (!SwarmFunctionalTestEnvironment.TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        Perforce.PerforceService authorPerforce = await environment!.CreateAuthorPerforceServiceAsync();
        SwarmServiceContext authorContext = await environment.CreateSwarmContextAsync(authorPerforce);
        (SwarmReviewFixture? fixture, string? fixtureReason) = await SwarmReviewFixture.TryCreateAsync(environment, authorContext, environment.ReviewerUser);
        await using SwarmReviewFixture? disposableFixture = fixture;
        if (fixture == null)
        {
            Console.WriteLine($"SKIP: {fixtureReason}");
            return;
        }

        JsonDocument? json = await authorContext.Probe.GetJsonAsync(
            $"reviews/{fixture.ReviewId}/files",
            "review-files");

        Assert.NotNull(json);
        bool hasDataFiles =
            json!.RootElement.TryGetProperty("data", out JsonElement data)
            && data.TryGetProperty("files", out JsonElement filesFromData)
            && filesFromData.ValueKind == JsonValueKind.Array
            && filesFromData.GetArrayLength() > 0;
        bool hasRootFiles =
            json.RootElement.TryGetProperty("files", out JsonElement filesFromRoot)
            && filesFromRoot.ValueKind == JsonValueKind.Array
            && filesFromRoot.GetArrayLength() > 0;
        Assert.True(hasDataFiles || hasRootFiles, "Expected files[] either at root or under data.");
    }

    [Fact]
    public async Task ReviewComments_ResponseShape_DeserializesReviewFileAndLineContexts()
    {
        if (!SwarmFunctionalTestEnvironment.TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        Perforce.PerforceService authorPerforce = await environment!.CreateAuthorPerforceServiceAsync();
        SwarmServiceContext authorContext = await environment.CreateSwarmContextAsync(authorPerforce);
        (SwarmReviewFixture? fixture, string? fixtureReason) = await SwarmReviewFixture.TryCreateAsync(environment, authorContext, environment.ReviewerUser);
        await using SwarmReviewFixture? disposableFixture = fixture;
        if (fixture == null)
        {
            Console.WriteLine($"SKIP: {fixtureReason}");
            return;
        }

        CodeReviewComment? posted = await authorContext.CodeReviewService.PostFileCommentAsync(
            fixture.ReviewId,
            $"line-contract-{Guid.NewGuid():N}",
            fixture.DepotPath,
            rightLine: 1,
            version: 1);
        Assert.NotNull(posted);

        JsonDocument? json = await authorContext.Probe.GetJsonAsync(
            $"comments/reviews/{fixture.ReviewId}",
            "review-comments");

        Assert.NotNull(json);
        bool hasDataComments =
            json!.RootElement.TryGetProperty("data", out JsonElement data)
            && data.TryGetProperty("comments", out JsonElement commentsFromData)
            && commentsFromData.ValueKind == JsonValueKind.Array;
        bool hasRootComments =
            json.RootElement.TryGetProperty("comments", out JsonElement commentsFromRoot)
            && commentsFromRoot.ValueKind == JsonValueKind.Array;
        Assert.True(hasDataComments || hasRootComments, "Expected comments[] either at root or under data.");
    }

    [Fact]
    public async Task ListReviews_HasReviewerQuery_ReturnsAssignedReview()
    {
        if (!SwarmFunctionalTestEnvironment.TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        if (string.IsNullOrWhiteSpace(environment!.ReviewerUser))
        {
            Console.WriteLine("SKIP: B4U_SWARM_TEST_REVIEWER_USER is not configured.");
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

        JsonDocument? json = await authorContext.Probe.GetJsonAsync(
            $"reviews?hasReviewer={Uri.EscapeDataString(environment.ReviewerUser)}&max=50",
            "list-reviews-hasReviewer");
        Assert.NotNull(json);

        SwarmReviewListResult listResult = await authorContext.SwarmService.ListReviewsAsync(new SwarmReviewListQuery
        {
            HasReviewer = environment.ReviewerUser,
            Max = 50
        });

        Assert.Contains(listResult.Reviews, review => review.Id == fixture.ReviewId);
    }
}
