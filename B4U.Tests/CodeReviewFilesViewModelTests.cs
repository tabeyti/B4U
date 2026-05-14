using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.CodeReview;
using B4U.Services.Base;
using B4U.ViewModels.Tools.CodeReview;

namespace B4U.Tests;

/// <summary>
/// Tests for CodeReviewFilesViewModel: version selector options,
/// initialization, reset, binary detection flag passthrough, and
/// limited-warning state.
/// </summary>
public sealed class CodeReviewFilesViewModelTests
{
    [Fact]
    public void Initialize_PopulatesVersionOptions()
    {
        var vm = CreateViewModel();
        var versions = new List<CodeReviewVersion>
        {
            new() { VersionNumber = 1, Change = 100, Pending = true },
            new() { VersionNumber = 2, Change = 200, Pending = false },
        };

        vm.Initialize(42, versions);

        // From: Base + 2 versions = 3 options
        Assert.Equal(3, vm.FromVersionOptions.Count);
        Assert.Equal("Base", vm.FromVersionOptions[0].Label);
        Assert.Contains("v1", vm.FromVersionOptions[1].Label);
        Assert.Contains("pending", vm.FromVersionOptions[1].Label);
        Assert.Contains("v2", vm.FromVersionOptions[2].Label);
        Assert.DoesNotContain("pending", vm.FromVersionOptions[2].Label);

        // To: 2 versions (no base)
        Assert.Equal(2, vm.ToVersionOptions.Count);
        Assert.Contains("v1", vm.ToVersionOptions[0].Label);
        Assert.Contains("v2", vm.ToVersionOptions[1].Label);
    }

    [Fact]
    public void Initialize_DefaultsToBaseToLatest()
    {
        var vm = CreateViewModel();
        var versions = new List<CodeReviewVersion>
        {
            new() { VersionNumber = 1, Change = 100 },
            new() { VersionNumber = 2, Change = 200 },
            new() { VersionNumber = 3, Change = 300 },
        };

        vm.Initialize(10, versions);

        Assert.Equal(0, vm.SelectedFromVersion);
        Assert.Equal(3, vm.SelectedToVersion);
    }

    [Fact]
    public void Initialize_EmptyVersions_NoOptions()
    {
        var vm = CreateViewModel();

        vm.Initialize(10, []);

        Assert.Single(vm.FromVersionOptions); // Just "Base"
        Assert.Empty(vm.ToVersionOptions);
        Assert.Equal(0, vm.SelectedFromVersion);
        Assert.Equal(0, vm.SelectedToVersion);
    }

    [Fact]
    public void Reset_ClearsAllState()
    {
        var vm = CreateViewModel();
        vm.Initialize(42, [new() { VersionNumber = 1, Change = 100 }]);

        vm.Reset();

        Assert.Equal(0, vm.ReviewId);
        Assert.Empty(vm.Files);
        Assert.Empty(vm.FromVersionOptions);
        Assert.Empty(vm.ToVersionOptions);
        Assert.Null(vm.ActiveVersionPair);
        Assert.Null(vm.SelectedFile);
        Assert.False(vm.IsLimited);
        Assert.Null(vm.ErrorMessage);
    }

    [Fact]
    public void VersionOption_ToString_ReturnsLabel()
    {
        var opt = new VersionOption(2, "v2 (CL 200)");
        Assert.Equal("v2 (CL 200)", opt.ToString());
    }

    [Fact]
    public void VersionOption_Base_HasVersionZero()
    {
        var opt = new VersionOption(0, "Base");
        Assert.Equal(0, opt.VersionNumber);
        Assert.Equal("Base", opt.Label);
    }

    [Fact]
    public async Task LoadFilesAsync_NoReviewId_DoesNothing()
    {
        var vm = CreateViewModel();
        // ReviewId is 0 by default
        await vm.LoadFilesAsync();

        Assert.Empty(vm.Files);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public void Initialize_SetsReviewId()
    {
        var vm = CreateViewModel();
        vm.Initialize(99, [new() { VersionNumber = 1, Change = 500 }]);

        Assert.Equal(99, vm.ReviewId);
    }

    [Fact]
    public void Initialize_StoresVersions()
    {
        var versions = new List<CodeReviewVersion>
        {
            new() { VersionNumber = 1, Change = 100 },
        };
        var vm = CreateViewModel();
        vm.Initialize(1, versions);

        Assert.Single(vm.Versions);
        Assert.Equal(100, vm.Versions[0].Change);
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────

    private static CodeReviewFilesViewModel CreateViewModel()
    {
        return new CodeReviewFilesViewModel(
            Serilog.Log.Logger,
            new StubCodeReviewService());
    }

    private sealed class StubCodeReviewService : ICodeReviewService
    {
        public string? CurrentUser => "testuser";

        public Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListFilter filter) =>
            Task.FromResult<IReadOnlyList<CodeReviewSummary>>([]);

        public Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListQuery query) =>
            Task.FromResult<IReadOnlyList<CodeReviewSummary>>([]);

        public Task<CodeReviewDetail?> GetReviewDetailAsync(int reviewId) =>
            Task.FromResult<CodeReviewDetail?>(null);

        public Task<CodeReviewFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null) =>
            Task.FromResult(new CodeReviewFilesResult());

        public Task<IReadOnlyList<CodeReviewActivity>> GetReviewActivityAsync(int reviewId) =>
            Task.FromResult<IReadOnlyList<CodeReviewActivity>>([]);

        public CodeReviewVersionPair? BuildVersionPair(IReadOnlyList<CodeReviewVersion> versions, int fromVersion, int toVersion) =>
            null;

        public B4U.Models.DiffRequest? BuildDiffRequest(CodeReviewVersionPair versionPair, CodeReviewFileChange file) =>
            null;

        public Task<CodeReviewComment?> PostReviewCommentAsync(int reviewId, string body) =>
            Task.FromResult<CodeReviewComment?>(null);

        public Task<CodeReviewComment?> PostFileCommentAsync(int reviewId, string body, string depotFile, int? rightLine = null, int? version = null, CodeReviewLineSide lineSide = CodeReviewLineSide.Right, string? content = null) =>
            Task.FromResult<CodeReviewComment?>(null);

        public Task<CodeReviewComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body) =>
            Task.FromResult<CodeReviewComment?>(null);

        public Task<bool> EditCommentAsync(int commentId, string body) =>
            Task.FromResult(false);

        public Task<bool> DeleteCommentAsync(int commentId) =>
            Task.FromResult(false);

        public Task<bool> UpdateTaskStateAsync(int commentId, CommentTaskState newState) =>
            Task.FromResult(false);

        public Task<bool> ApproveReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> RejectReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> RequestRevisionsAsync(int reviewId, string? comment = null) => Task.FromResult(false);
        public Task<bool> ArchiveReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> JoinReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> LeaveReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> AddReviewersAsync(int reviewId, List<string> users, bool required = false) => Task.FromResult(false);
        public Task<bool> RemoveReviewersAsync(int reviewId, List<string> users) => Task.FromResult(false);
        public Task<bool> UpdateDescriptionAsync(int reviewId, string description) => Task.FromResult(false);
        public Task<bool> AppendChangeAsync(int reviewId, string changeId) => Task.FromResult(false);
        public Task<bool> ReplaceChangeAsync(int reviewId, string changeId) => Task.FromResult(false);
        public Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null) => Task.FromResult(false);
        public Task<bool> AddReactionAsync(int commentId, string emoji) => Task.FromResult(false);
        public Task<bool> RemoveReactionAsync(int commentId, string emoji) => Task.FromResult(false);
    }
}
