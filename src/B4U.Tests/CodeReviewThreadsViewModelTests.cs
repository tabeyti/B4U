using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Models.CodeReview;
using B4U.Services.Base;
using B4U.ViewModels.Tools.CodeReview;
using Xunit;

namespace B4U.Tests;

public class CodeReviewThreadsViewModelTests
{
    // ──────────────────────────────────────────────────────────────
    // Initialize
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void Initialize_SeparatesReviewAndFileThreads()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            MakeThread(1, filePath: null),                          // review-level
            MakeThread(2, filePath: "//depot/main/foo.cpp"),         // file-level
            MakeThread(3, filePath: null, isDescription: true),     // description-level
            MakeThread(4, filePath: "//depot/main/bar.cpp"),         // file-level
        };

        vm.Initialize(100, threads);

        Assert.Equal(2, vm.ReviewThreads.Count);   // review-level + description
        Assert.Empty(vm.FileThreads);               // no file selected yet
    }

    // ──────────────────────────────────────────────────────────────
    // SetSelectedFile
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void SetSelectedFile_FiltersFileThreads()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            MakeThread(1, filePath: null),
            MakeThread(2, filePath: "//depot/main/foo.cpp"),
            MakeThread(3, filePath: "//depot/main/foo.cpp"),
            MakeThread(4, filePath: "//depot/main/bar.cpp"),
        };

        vm.Initialize(100, threads);
        vm.SetSelectedFile("//depot/main/foo.cpp");

        Assert.Equal(2, vm.FileThreads.Count);
    }

    [Fact]
    public void SetSelectedFile_Null_ClearsFileThreads()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            MakeThread(1, filePath: "//depot/main/foo.cpp"),
        };

        vm.Initialize(100, threads);
        vm.SetSelectedFile("//depot/main/foo.cpp");
        Assert.Single(vm.FileThreads);

        vm.SetSelectedFile(null);
        Assert.Empty(vm.FileThreads);
    }

    [Fact]
    public void SetSelectedFile_CaseInsensitive()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            MakeThread(1, filePath: "//depot/Main/Foo.CPP"),
        };

        vm.Initialize(100, threads);
        vm.SetSelectedFile("//depot/main/foo.cpp");

        Assert.Single(vm.FileThreads);
    }

    // ──────────────────────────────────────────────────────────────
    // Reset
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void Reset_ClearsAllState()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            MakeThread(1, filePath: null),
            MakeThread(2, filePath: "//depot/main/foo.cpp"),
        };

        vm.Initialize(100, threads);
        vm.SetSelectedFile("//depot/main/foo.cpp");

        vm.Reset();

        Assert.Empty(vm.ReviewThreads);
        Assert.Empty(vm.FileThreads);
    }

    // ──────────────────────────────────────────────────────────────
    // Composer state
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void BeginEditComment_SetsComposerState()
    {
        var vm = CreateViewModel();
        vm.Initialize(100, []);

        var comment = new CodeReviewComment
        {
            CommentId = 42,
            Body = "Original text",
            Author = "testuser"
        };

        vm.BeginEditComment(comment);

        Assert.True(vm.IsComposerOpen);
        Assert.Equal("Original text", vm.ComposerBody);
        Assert.Equal(42, vm.EditingCommentId);
        Assert.Null(vm.ReplyToCommentId);
    }

    // ──────────────────────────────────────────────────────────────
    // File composer
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void FileComposer_TracksOpenCloseState()
    {
        var vm = CreateViewModel();
        vm.Initialize(100, []);
        vm.SetSelectedFile("//depot/main/foo.cpp");

        // Simulate opening file composer (command sets these properties)
        vm.IsFileComposerOpen = true;
        vm.FileComposerBody = "draft comment";

        Assert.True(vm.IsFileComposerOpen);
        Assert.Equal("draft comment", vm.FileComposerBody);
    }

    [Fact]
    public void SetSelectedFile_ClosesFileComposer()
    {
        var vm = CreateViewModel();
        vm.Initialize(100, []);
        vm.SetSelectedFile("//depot/main/foo.cpp");
        vm.IsFileComposerOpen = true;
        vm.FileComposerBody = "draft";

        vm.SetSelectedFile("//depot/main/bar.cpp");

        Assert.False(vm.IsFileComposerOpen);
        Assert.Equal(string.Empty, vm.FileComposerBody);
    }

    [Fact]
    public void Reset_ClearsFileComposer()
    {
        var vm = CreateViewModel();
        vm.Initialize(100, []);
        vm.SetSelectedFile("//depot/main/foo.cpp");
        vm.IsFileComposerOpen = true;
        vm.FileComposerBody = "draft";

        vm.Reset();

        Assert.False(vm.IsFileComposerOpen);
        Assert.Equal(string.Empty, vm.FileComposerBody);
    }

    // ──────────────────────────────────────────────────────────────
    // File threads sorted by line
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void FileThreads_SortedByLineNumber()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            MakeThread(1, filePath: "//depot/main/foo.cpp", rightLine: 50),
            MakeThread(2, filePath: "//depot/main/foo.cpp", rightLine: 10),
            MakeThread(3, filePath: "//depot/main/foo.cpp", rightLine: null),
            MakeThread(4, filePath: "//depot/main/foo.cpp", rightLine: 30),
        };

        vm.Initialize(100, threads);
        vm.SetSelectedFile("//depot/main/foo.cpp");

        Assert.Equal(4, vm.FileThreads.Count);
        Assert.Equal(10, vm.FileThreads[0].RightLine);
        Assert.Equal(30, vm.FileThreads[1].RightLine);
        Assert.Equal(50, vm.FileThreads[2].RightLine);
        Assert.Null(vm.FileThreads[3].RightLine);  // null sorts last
    }

    // ──────────────────────────────────────────────────────────────
    // Version tracking
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void SetSelectedVersion_TracksVersion()
    {
        var vm = CreateViewModel();
        vm.Initialize(100, []);

        vm.SetSelectedVersion(3);
        Assert.Equal(3, vm.SelectedVersion);

        vm.SetSelectedVersion(null);
        Assert.Null(vm.SelectedVersion);
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────

    private static CodeReviewThreadsViewModel CreateViewModel()
    {
        return new CodeReviewThreadsViewModel(
            Serilog.Log.Logger,
            new StubCodeReviewService());
    }

    private static CodeReviewThreadsViewModel CreateViewModel(ICodeReviewService service)
    {
        return new CodeReviewThreadsViewModel(
            Serilog.Log.Logger,
            service);
    }

    // ──────────────────────────────────────────────────────────────
    // ToggleReactionAsync
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task ToggleReactionAsync_AddsReactionWhenNotPresent()
    {
        var svc = new ReactionCapturingService();
        var vm = CreateViewModel(svc);
        var comment = new CodeReviewComment { CommentId = 42, Reactions = [] };

        await vm.ToggleReactionAsync(comment, "1f44d");

        Assert.Equal(42, svc.LastAddedCommentId);
        Assert.Equal("1f44d", svc.LastAddedEmoji);
        Assert.Null(svc.LastRemovedCommentId);
    }

    [Fact]
    public async Task ToggleReactionAsync_RemovesReactionWhenAlreadyPresent()
    {
        var svc = new ReactionCapturingService();
        var vm = CreateViewModel(svc);
        var comment = new CodeReviewComment
        {
            CommentId = 99,
            Reactions = [new CommentReaction { Emoji = "1f44d", Users = ["testuser"], HasCurrentUser = true }]
        };

        await vm.ToggleReactionAsync(comment, "1f44d");

        Assert.Equal(99, svc.LastRemovedCommentId);
        Assert.Equal("1f44d", svc.LastRemovedEmoji);
        Assert.Null(svc.LastAddedCommentId);
    }

    [Fact]
    public async Task ToggleReactionAsync_RemovesReactionWhenCurrentUserIsInUserList()
    {
        var svc = new ReactionCapturingService();
        var vm = CreateViewModel(svc);
        var comment = new CodeReviewComment
        {
            CommentId = 100,
            Reactions = [new CommentReaction { Emoji = "1f44d", Users = ["DOMAIN\\testuser"], HasCurrentUser = false }]
        };

        await vm.ToggleReactionAsync(comment, "1f44d");

        Assert.Equal(100, svc.LastRemovedCommentId);
        Assert.Equal("1f44d", svc.LastRemovedEmoji);
        Assert.Null(svc.LastAddedCommentId);
    }

    // ──────────────────────────────────────────────────────────────
    // NavigateToCommentLineAsync
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task NavigateToCommentLineAsync_InvokesCallback()
    {
        var vm = CreateViewModel();
        CodeReviewLineAnchor? navigatedLine = null;
        vm.SetNavigateToCommentLineCallback(anchor => { navigatedLine = anchor; return Task.CompletedTask; });

        var thread = MakeThread(1, filePath: "//depot/foo.cpp", rightLine: 42);
        await vm.NavigateToCommentLineAsync(thread);

        Assert.Equal(new CodeReviewLineAnchor(CodeReviewLineSide.Right, 42), navigatedLine);
    }

    [Fact]
    public async Task NavigateToCommentLineAsync_NoRightLine_DoesNotInvoke()
    {
        var vm = CreateViewModel();
        CodeReviewLineAnchor? navigatedLine = null;
        vm.SetNavigateToCommentLineCallback(anchor => { navigatedLine = anchor; return Task.CompletedTask; });

        var thread = MakeThread(1, filePath: "//depot/foo.cpp", rightLine: null);
        await vm.NavigateToCommentLineAsync(thread);

        Assert.Null(navigatedLine);
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────

    private static CodeReviewThread MakeThread(int id, string? filePath, bool isDescription = false, int? rightLine = null)
    {
        return new CodeReviewThread
        {
            ThreadId = id,
            RootComment = new CodeReviewComment
            {
                CommentId = id,
                Body = $"Thread {id}",
                Author = "user1",
                CreatedUtc = DateTime.UtcNow
            },
            FilePath = filePath,
            RightLine = rightLine,
            IsDescriptionComment = isDescription,
        };
    }

    private class StubCodeReviewService : ICodeReviewService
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

        public Task<bool> SetReviewFileReadAsync(int reviewId, CodeReviewFileChange file, bool isRead, int version) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<CodeReviewActivity>> GetReviewActivityAsync(int reviewId) =>
            Task.FromResult<IReadOnlyList<CodeReviewActivity>>([]);

        public CodeReviewVersionPair? BuildVersionPair(IReadOnlyList<CodeReviewVersion> versions, int fromVersion, int toVersion) =>
            null;

        public DiffRequest? BuildDiffRequest(CodeReviewVersionPair versionPair, CodeReviewFileChange file) =>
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

        public Task<bool> ApproveReviewAsync(int reviewId, string? comment = null) => Task.FromResult(false);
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
        public virtual Task<bool> AddReactionAsync(int commentId, string emoji) => Task.FromResult(false);
        public virtual Task<bool> RemoveReactionAsync(int commentId, string emoji) => Task.FromResult(false);
    }

    private sealed class ReactionCapturingService : StubCodeReviewService
    {
        public int? LastAddedCommentId { get; private set; }
        public string? LastAddedEmoji { get; private set; }
        public int? LastRemovedCommentId { get; private set; }
        public string? LastRemovedEmoji { get; private set; }

        public override Task<bool> AddReactionAsync(int commentId, string emoji)
        {
            LastAddedCommentId = commentId;
            LastAddedEmoji = emoji;
            return Task.FromResult(true);
        }

        public override Task<bool> RemoveReactionAsync(int commentId, string emoji)
        {
            LastRemovedCommentId = commentId;
            LastRemovedEmoji = emoji;
            return Task.FromResult(true);
        }
    }
}
