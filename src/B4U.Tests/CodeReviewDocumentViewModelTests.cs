using System;
using System.Collections.Generic;
using System.Reflection;
using Avalonia.Headless.XUnit;
using B4U.Models.CodeReview;
using B4U.Services.Base;
using B4U.Tests.Stubs;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.CodeReview;
using ReactiveUI;

namespace B4U.Tests;

/// <summary>
/// Tests for CodeReviewDocumentViewModel property defaults, computed tab
/// visibility, MatchesReviewId, IsLivePreview, and Reset.
///
/// Includes Files Changed loading while a review is being opened.
/// </summary>
public sealed class CodeReviewDocumentViewModelTests
{
    [AvaloniaFact]
    public void DefaultState_OverviewTabIsActive()
    {
        var vm = CreateViewModel();

        Assert.Equal(0, vm.ActiveTabIndex);
    }

    [AvaloniaFact]
    public void MatchesReviewId_InitialState_MatchesZero()
    {
        var vm = CreateViewModel();
        Assert.True(vm.MatchesReviewId(0));
        Assert.False(vm.MatchesReviewId(42));
    }

    [AvaloniaFact]
    public void IsLivePreview_DefaultsFalse()
    {
        var vm = CreateViewModel();
        Assert.False(vm.IsLivePreview);
    }

    [AvaloniaFact]
    public void IsLivePreview_CanBeSetViaInit()
    {
        var vm = new CodeReviewDocumentViewModel(
            Serilog.Log.Logger,
            new StubCodeReviewService(),
            new CodeReviewStubSwarmService(),
            new StubDiffCoordinatorService(),
            new StubDiffToolProvider(),
            new StubApproveReviewDialogService())
        {
            IsLivePreview = true
        };

        Assert.True(vm.IsLivePreview);
    }

    [AvaloniaFact]
    public void Reset_ClearsAllStateToDefaults()
    {
        var vm = CreateViewModel();

        vm.Reset();

        Assert.Equal(0, vm.ReviewId);
        Assert.Null(vm.ReviewDetail);
        Assert.Null(vm.ErrorMessage);
        Assert.Equal("Review", vm.Title);
        Assert.Equal(0, vm.ActiveTabIndex);
        Assert.Empty(vm.Activities);
        Assert.Empty(vm.FilesVm.Files);
    }

    [AvaloniaFact]
    public void Reset_IsIdempotent()
    {
        var vm = CreateViewModel();
        vm.Reset();
        vm.Reset();

        Assert.Equal(0, vm.ActiveTabIndex);
        Assert.Equal("Review", vm.Title);
    }

    [AvaloniaFact]
    public void DockProperties_DefaultsCorrect()
    {
        var vm = CreateViewModel();

        Assert.False(vm.CanFloat);
        Assert.False(vm.CanPin);
        Assert.True(vm.CanDockAsDocument);
    }

    [AvaloniaFact]
    public void ActivitiesAndFiles_InitiallyEmpty()
    {
        var vm = CreateViewModel();

        Assert.Empty(vm.Activities);
        Assert.Empty(vm.FilesVm.Files);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData(1)]
    public async Task FilesTabOpenedDuringReviewLoad_UsesLatestAvailableVersion(int? firstAvailableVersion)
    {
        var initialDetail = new TaskCompletionSource<CodeReviewDetail?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new StubCodeReviewService
        {
            InitialDetail = initialDetail.Task,
            RefreshedDetail = new CodeReviewDetail
            {
                ReviewId = 42,
                Versions = firstAvailableVersion is int version ? [new() { VersionNumber = version, Change = 100 }] : []
            },
            FileResult = new CodeReviewFilesResult
            {
                Files = [new() { DepotPath = "//depot/main/file.txt", Action = "edit" }]
            }
        };
        var vm = CreateViewModel(service);

        Task opening = vm.LoadReviewAsync(42);
        vm.ActiveTabIndex = 2;

        Assert.Equal(1, service.DetailRequests);
        Assert.Empty(service.RequestedFileVersions);

        initialDetail.SetResult(new CodeReviewDetail { ReviewId = 42 });
        await opening;

        Assert.Equal(firstAvailableVersion, Assert.Single(service.RequestedFileVersions));
        Assert.Equal("//depot/main/file.txt", Assert.Single(vm.FilesVm.Files).DepotPath);
    }

    [AvaloniaFact]
    public void TaskItems_InitiallyEmpty()
    {
        var vm = CreateViewModel();

        Assert.Empty(vm.TaskItems);
    }

    [AvaloniaFact]
    public void Reset_ClearsTaskItems()
    {
        var vm = CreateViewModel();
        // Manually add a task item then reset
        vm.TaskItems.Add(new TaskItem
        {
            Comment = new CodeReviewComment
            {
                CommentId = 1, Author = "alice", Body = "Fix",
                TaskState = CommentTaskState.Open,
                CreatedUtc = DateTime.UtcNow
            },
            Thread = new CodeReviewThread
            {
                ThreadId = 1,
                RootComment = new CodeReviewComment
                {
                    CommentId = 1, Author = "alice", Body = "Fix",
                    TaskState = CommentTaskState.Open,
                    CreatedUtc = DateTime.UtcNow
                },
                Replies = []
            }
        });
        Assert.Single(vm.TaskItems);

        vm.Reset();

        Assert.Empty(vm.TaskItems);
    }

    [AvaloniaFact]
    public void ReviewDetail_Tasks_DefaultsToEmpty()
    {
        var vm = CreateViewModel();
        vm.ReviewDetail = new CodeReviewDetail
        {
            ReviewId = 100,
            Author = "alice",
            Description = "Test"
        };

        Assert.NotNull(vm.ReviewDetail.Tasks);
        Assert.False(vm.ReviewDetail.Tasks.HasTasks);
        Assert.Equal(0, vm.ReviewDetail.Tasks.Total);
    }

    [AvaloniaFact]
    public void ReviewDetail_Tasks_ReflectsPopulatedSummary()
    {
        var vm = CreateViewModel();
        vm.ReviewDetail = new CodeReviewDetail
        {
            ReviewId = 100,
            Author = "alice",
            Description = "Test",
            Tasks = new TaskSummary { Total = 3, Open = 1, Addressed = 1, Verified = 1 }
        };

        Assert.True(vm.ReviewDetail.Tasks.HasTasks);
        Assert.Equal(3, vm.ReviewDetail.Tasks.Total);
        Assert.Equal(1, vm.ReviewDetail.Tasks.Open);
        Assert.Equal("2/3 resolved", vm.ReviewDetail.Tasks.ProgressLabel);
    }

    // ──────────────────────────────────────────────────────────────
    // Milestone 6: Transition gating properties
    // ──────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void TransitionProperties_DefaultToFalse_WhenNoDetail()
    {
        var vm = CreateViewModel();

        Assert.False(vm.CanApprove);
        Assert.False(vm.CanReject);
        Assert.False(vm.CanRequestRevisions);
        Assert.False(vm.CanArchive);
        Assert.False(vm.CanJoin);
        Assert.False(vm.CanLeave);
    }

    [AvaloniaFact]
    public void CanApprove_True_WhenTransitionAllowed()
    {
        var vm = CreateViewModelWithDetail(new CodeReviewTransitions { CanApprove = true });

        Assert.True(vm.CanApprove);
        Assert.False(vm.CanReject);
        Assert.False(vm.CanRequestRevisions);
        Assert.False(vm.CanArchive);
    }

    [AvaloniaFact]
    public void CanReject_True_WhenTransitionAllowed()
    {
        var vm = CreateViewModelWithDetail(new CodeReviewTransitions { CanReject = true });

        Assert.False(vm.CanApprove);
        Assert.True(vm.CanReject);
    }

    [AvaloniaFact]
    public void CanRequestRevisions_True_WhenTransitionAllowed()
    {
        var vm = CreateViewModelWithDetail(new CodeReviewTransitions { CanNeedsRevision = true });

        Assert.True(vm.CanRequestRevisions);
    }

    [AvaloniaFact]
    public void CanArchive_True_WhenTransitionAllowed()
    {
        var vm = CreateViewModelWithDetail(new CodeReviewTransitions { CanArchive = true });

        Assert.True(vm.CanArchive);
    }

    [AvaloniaFact]
    public void AllTransitions_Allowed_Simultaneously()
    {
        var vm = CreateViewModelWithDetail(new CodeReviewTransitions
        {
            CanApprove = true,
            CanReject = true,
            CanNeedsRevision = true,
            CanArchive = true
        });

        Assert.True(vm.CanApprove);
        Assert.True(vm.CanReject);
        Assert.True(vm.CanRequestRevisions);
        Assert.True(vm.CanArchive);
    }

    // ──────────────────────────────────────────────────────────────
    // Milestone 6: Participation checks
    // ──────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void IsCurrentUserParticipant_True_WhenInList()
    {
        var vm = CreateViewModelWithDetail(
            participants: [
                new CodeReviewParticipant { User = "testuser", Role = CodeReviewParticipantRole.Reviewer }
            ]);

        Assert.True(vm.IsCurrentUserParticipant);
    }

    [AvaloniaFact]
    public void IsCurrentUserParticipant_False_WhenNotInList()
    {
        var vm = CreateViewModelWithDetail(
            participants: [
                new CodeReviewParticipant { User = "otheruser", Role = CodeReviewParticipantRole.Reviewer }
            ]);

        Assert.False(vm.IsCurrentUserParticipant);
    }

    [AvaloniaFact]
    public void IsCurrentUserAuthor_True_WhenAuthor()
    {
        var vm = CreateViewModelWithDetail(author: "testuser");

        Assert.True(vm.IsCurrentUserAuthor);
    }

    [AvaloniaFact]
    public void IsCurrentUserAuthor_False_WhenNotAuthor()
    {
        var vm = CreateViewModelWithDetail(author: "otheruser");

        Assert.False(vm.IsCurrentUserAuthor);
    }

    [AvaloniaFact]
    public void CanJoin_True_WhenNotParticipant()
    {
        var vm = CreateViewModelWithDetail(
            participants: [
                new CodeReviewParticipant { User = "otheruser", Role = CodeReviewParticipantRole.Reviewer }
            ]);

        Assert.True(vm.CanJoin);
        Assert.False(vm.CanLeave);
    }

    [AvaloniaFact]
    public void CanLeave_True_WhenParticipantButNotAuthor()
    {
        var vm = CreateViewModelWithDetail(
            author: "someoneelse",
            participants: [
                new CodeReviewParticipant { User = "testuser", Role = CodeReviewParticipantRole.Reviewer },
                new CodeReviewParticipant { User = "someoneelse", Role = CodeReviewParticipantRole.Author }
            ]);

        Assert.True(vm.CanLeave);
        Assert.False(vm.CanJoin);
    }

    [AvaloniaFact]
    public void CanLeave_False_WhenAuthor()
    {
        var vm = CreateViewModelWithDetail(
            author: "testuser",
            participants: [
                new CodeReviewParticipant { User = "testuser", Role = CodeReviewParticipantRole.Author }
            ]);

        Assert.False(vm.CanLeave);
    }

    // ──────────────────────────────────────────────────────────────
    // Milestone 6: Action state
    // ──────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void IsActionBusy_DefaultsFalse()
    {
        var vm = CreateViewModel();
        Assert.False(vm.IsActionBusy);
    }

    [AvaloniaFact]
    public void ActionErrorMessage_DefaultsNull()
    {
        var vm = CreateViewModel();
        Assert.Null(vm.ActionErrorMessage);
    }

    [AvaloniaFact]
    public void Reset_ClearsActionErrorMessage()
    {
        var vm = CreateViewModel();
        // We can't easily set ActionErrorMessage without running an action,
        // but Reset should be safe to call and clear it to null
        vm.Reset();
        Assert.Null(vm.ActionErrorMessage);
        Assert.False(vm.IsActionBusy);
    }

    [AvaloniaFact]
    public async Task NavigateToCommentLine_EnsuresDiffToolVisible()
    {
        var diffToolProvider = new TestDiffToolProvider();
        var vm = new CodeReviewDocumentViewModel(
            Serilog.Log.Logger,
            new StubCodeReviewService(),
            new CodeReviewStubSwarmService(),
            new StubDiffCoordinatorService(),
            diffToolProvider,
            new StubApproveReviewDialogService());

        vm.ReviewId = 101;
        var depotPath = "//depot/main/test.txt";
        vm.FilesVm.Files.Add(new CodeReviewFileChange { DepotPath = depotPath, Action = "edit", RelativePath = "test.txt" });
        vm.FilesVm.SelectedFile = vm.FilesVm.Files[0];

        var thread = new CodeReviewThread
        {
            ThreadId = 1,
            FilePath = depotPath,
            RightLine = 7,
            RootComment = new CodeReviewComment { CommentId = 1, Author = "alice", Body = "line", CreatedUtc = DateTime.UtcNow },
            Replies = []
        };

        vm.ThreadsVm.Initialize(vm.ReviewId, [thread]);
        vm.ThreadsVm.SetSelectedFile(depotPath);

        MethodInfo? attachMethod = typeof(CodeReviewDocumentViewModel).GetMethod(
            "AttachReviewContextToPreviewDiff",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(attachMethod);
        attachMethod!.Invoke(vm, null);

        await vm.ThreadsVm.NavigateToCommentLineAsync(thread);

        Assert.True(diffToolProvider.EnsureVisibleCalled);
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────

    private static CodeReviewDocumentViewModel CreateViewModel(StubCodeReviewService? service = null)
    {
        return new CodeReviewDocumentViewModel(
            Serilog.Log.Logger,
            service ?? new StubCodeReviewService(),
            new CodeReviewStubSwarmService(),
            new StubDiffCoordinatorService(),
            new StubDiffToolProvider(),
            new StubApproveReviewDialogService());
    }

    private static CodeReviewDocumentViewModel CreateViewModelWithDetail(
        CodeReviewTransitions? transitions = null,
        string author = "otheruser",
        IReadOnlyList<CodeReviewParticipant>? participants = null)
    {
        var vm = CreateViewModel();
        vm.ReviewDetail = new CodeReviewDetail
        {
            ReviewId = 100,
            Author = author,
            Description = "Test review",
            Transitions = transitions ?? new CodeReviewTransitions(),
            Participants = participants ?? []
        };
        return vm;
    }

    /// <summary>
    /// Minimal ICodeReviewService stub with configurable review detail and file results.
    /// </summary>
    private sealed class StubCodeReviewService : ICodeReviewService
    {
        public string? CurrentUser => "testuser";
        public Task<CodeReviewDetail?>? InitialDetail { get; init; }
        public CodeReviewDetail? RefreshedDetail { get; init; }
        public CodeReviewFilesResult FileResult { get; init; } = new();
        public int DetailRequests { get; private set; }
        public List<int?> RequestedFileVersions { get; } = [];

        public Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListFilter filter) =>
            Task.FromResult<IReadOnlyList<CodeReviewSummary>>([]);

        public Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListQuery query) =>
            Task.FromResult<IReadOnlyList<CodeReviewSummary>>([]);

        public Task<CodeReviewDetail?> GetReviewDetailAsync(int reviewId) =>
            ++DetailRequests == 1 && InitialDetail != null ? InitialDetail : Task.FromResult(RefreshedDetail);

        public Task<CodeReviewFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null)
        {
            RequestedFileVersions.Add(toVersion);
            return Task.FromResult(FileResult);
        }

        public Task<bool> SetReviewFileReadAsync(int reviewId, CodeReviewFileChange file, bool isRead, int version) =>
            Task.FromResult(false);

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
        public Task<bool> AddReactionAsync(int commentId, string emoji) => Task.FromResult(false);
        public Task<bool> RemoveReactionAsync(int commentId, string emoji) => Task.FromResult(false);
    }

    private sealed class StubDiffCoordinatorService : IDiffCoordinatorService
    {
        public Task ShowDiffRequestAsync(B4U.Models.DiffRequest request, bool usePreviewTab = false) => Task.CompletedTask;
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowDiffAsync(B4U.Perforce.Models.FileDiff diff, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles) { }
    }

    private sealed class StubApproveReviewDialogService : IApproveReviewDialogService
    {
        public Task<ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId) =>
            Task.FromResult<ApproveReviewDialogResult?>(new ApproveReviewDialogResult(true, null));
    }

    private sealed class StubDiffToolProvider : IDiffToolProvider
    {
        public DiffToolViewModel GetDiffTool() => throw new NotImplementedException();
        public void EnsureDiffToolVisible() { }
        public DiffDocumentViewModel? GetPreviewDocument() => null;
    }

    private sealed class TestDiffToolProvider : IDiffToolProvider
    {
        public bool EnsureVisibleCalled { get; private set; }

        private readonly DiffDocumentViewModel _previewDocument = new(
            new FakeLogger(),
            new B4U.Perforce.PerforceService(new FakeLogger()),
            new FakeClipboardService(),
            new FakeNotificationService());

        public DiffToolViewModel GetDiffTool() => throw new NotImplementedException();

        public void EnsureDiffToolVisible()
        {
            EnsureVisibleCalled = true;
        }

        public DiffDocumentViewModel? GetPreviewDocument() => _previewDocument;
    }

    private sealed class FakeLogger : Serilog.ILogger
    {
        public void Write(Serilog.Events.LogEvent logEvent) { }
    }

    private sealed class FakeClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
