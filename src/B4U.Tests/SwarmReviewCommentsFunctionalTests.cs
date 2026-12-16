using System.Text.Json;
using B4U.Models.CodeReview;
using B4U.ViewModels.Tools.CodeReview;
using Serilog;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class SwarmReviewCommentsFunctionalTests
{
    [Fact]
    public async Task LineComment_PostedFromService_RoundTripsWithFileLineAndVersion()
    {
        if (!SwarmFunctionalTestEnvironment.TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        var authorPerforce = await environment!.CreateAuthorPerforceServiceAsync();
        SwarmServiceContext authorContext = await environment.CreateSwarmContextAsync(authorPerforce);
        (SwarmReviewFixture? fixture, string? fixtureReason) =
            await SwarmReviewFixture.TryCreateAsync(environment, authorContext, environment.ReviewerUser);
        await using SwarmReviewFixture? disposableFixture = fixture;
        if (fixture == null)
        {
            Console.WriteLine($"SKIP: {fixtureReason}");
            return;
        }

        string marker = $"line-roundtrip-{Guid.NewGuid():N}";
        CodeReviewComment? posted = await authorContext.CodeReviewService.PostFileCommentAsync(
            fixture.ReviewId,
            marker,
            fixture.DepotPath,
            rightLine: 1,
            version: 1);
        Assert.NotNull(posted);

        JsonDocument? commentsJson = await authorContext.Probe.GetJsonAsync(
            $"comments/reviews/{fixture.ReviewId}",
            "comments-after-line-post");
        Assert.NotNull(commentsJson);

        CodeReviewDetail? detail = await authorContext.CodeReviewService.GetReviewDetailAsync(fixture.ReviewId);
        Assert.NotNull(detail);

        CodeReviewThread? lineThread = detail!.Threads.FirstOrDefault(t =>
            string.Equals(t.FilePath, fixture.DepotPath, StringComparison.OrdinalIgnoreCase)
            && string.Equals(t.RootComment.Body, marker, StringComparison.Ordinal)
            && ((t.RightLine ?? t.LeftLine) == 1));
        Assert.NotNull(lineThread);
    }

    [Fact]
    public async Task FileCommentCounts_PersistAfterReloadingReviewAndFiles()
    {
        if (!SwarmFunctionalTestEnvironment.TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        var authorPerforce = await environment!.CreateAuthorPerforceServiceAsync();
        SwarmServiceContext authorContext = await environment.CreateSwarmContextAsync(authorPerforce);
        (SwarmReviewFixture? fixture, string? fixtureReason) =
            await SwarmReviewFixture.TryCreateAsync(environment, authorContext, environment.ReviewerUser);
        await using SwarmReviewFixture? disposableFixture = fixture;
        if (fixture == null)
        {
            Console.WriteLine($"SKIP: {fixtureReason}");
            return;
        }

        string marker = $"file-count-{Guid.NewGuid():N}";
        CodeReviewComment? posted = await authorContext.CodeReviewService.PostFileCommentAsync(
            fixture.ReviewId,
            marker,
            fixture.DepotPath,
            rightLine: 1,
            version: 1);
        Assert.NotNull(posted);

        CodeReviewDetail? detail = await authorContext.CodeReviewService.GetReviewDetailAsync(fixture.ReviewId);
        Assert.NotNull(detail);

        var filesVm = new CodeReviewFilesViewModel(Log.Logger, authorContext.CodeReviewService);
        filesVm.Initialize(detail!.ReviewId, detail.Versions);
        await filesVm.LoadFilesAsync();
        filesVm.UpdateCommentCounts(detail.Threads);

        CodeReviewFileChange? targetFile = filesVm.Files.FirstOrDefault(f =>
            string.Equals(f.DepotPath, fixture.DepotPath, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(targetFile);
        Assert.True(targetFile!.CommentCount > 0);

        // Rebuild service/viewmodel state to prove counts survive refresh/reload.
        SwarmServiceContext freshContext = await environment.CreateSwarmContextAsync(authorPerforce);
        CodeReviewDetail? refreshedDetail = await freshContext.CodeReviewService.GetReviewDetailAsync(fixture.ReviewId);
        Assert.NotNull(refreshedDetail);

        var refreshedFilesVm = new CodeReviewFilesViewModel(Log.Logger, freshContext.CodeReviewService);
        refreshedFilesVm.Initialize(refreshedDetail!.ReviewId, refreshedDetail.Versions);
        await refreshedFilesVm.LoadFilesAsync();
        refreshedFilesVm.UpdateCommentCounts(refreshedDetail.Threads);

        CodeReviewFileChange? refreshedTarget = refreshedFilesVm.Files.FirstOrDefault(f =>
            string.Equals(f.DepotPath, fixture.DepotPath, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(refreshedTarget);
        Assert.True(refreshedTarget!.CommentCount > 0);
    }
}
