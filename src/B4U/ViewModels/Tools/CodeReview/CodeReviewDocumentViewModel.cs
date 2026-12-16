using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Dock.Model.ReactiveUI.Controls;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Models;
using B4U.Models.CodeReview;
using B4U.Models.Swarm;
using B4U.Services.Base;
using B4U.ViewModels.Tools;

namespace B4U.ViewModels.Tools.CodeReview;

/// <summary>
/// Document for a single opened review. Owns the loaded review detail and
/// delegates to sub-viewmodels for each visual region.
/// </summary>
public partial class CodeReviewDocumentViewModel : Document
{
    private readonly ILogger _logger;
    private readonly ICodeReviewService _codeReviewService;
    private readonly ISwarmService _swarmService;
    private readonly IDiffCoordinatorService _diffCoordinator;
    private readonly IDiffToolProvider _diffToolProvider;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IApproveReviewDialogService _approveReviewDialogService;

    [Reactive] private int _reviewId;
    [Reactive] private CodeReviewDetail? _reviewDetail;
    [Reactive] private bool _isLoading;
    [Reactive] private string? _errorMessage;
    [Reactive] private int _activeTabIndex;
    [Reactive] private DateTime _lastRefreshedUtc;
    [Reactive] private bool _isActivityLoaded;
    [Reactive] private bool _isFilesLoaded;
    [Reactive] private bool _isActionBusy;
    [Reactive] private string? _actionErrorMessage;

    private Task? _filesTabLoad;

    public ObservableCollection<CodeReviewActivity> Activities { get; } = new();

    /// <summary>
    /// Flattened list of all task comments across all threads for the Overview task list.
    /// </summary>
    public ObservableCollection<TaskItem> TaskItems { get; } = new();

    // ──────────────────────────────────────────────────────────────
    // Transition-derived reactive properties
    // ──────────────────────────────────────────────────────────────

    public bool CanApprove => ReviewDetail?.Transitions.CanApprove == true && !IsActionBusy;
    public bool CanReject => ReviewDetail?.Transitions.CanReject == true && !IsActionBusy;
    public bool CanRequestRevisions => ReviewDetail?.Transitions.CanNeedsRevision == true && !IsActionBusy;
    public bool CanArchive => ReviewDetail?.Transitions.CanArchive == true && !IsActionBusy;

    /// <summary>
    /// Whether the current user is already a participant on this review.
    /// </summary>
    public bool IsCurrentUserParticipant =>
        ReviewDetail != null
        && !string.IsNullOrEmpty(_codeReviewService.CurrentUser)
        && ReviewDetail.Participants.Any(p =>
            string.Equals(p.User, _codeReviewService.CurrentUser, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether the current user is the author of this review.
    /// </summary>
    public bool IsCurrentUserAuthor =>
        ReviewDetail != null
        && string.Equals(ReviewDetail.Author, _codeReviewService.CurrentUser, StringComparison.OrdinalIgnoreCase);

    public bool CanJoin => ReviewDetail != null && !IsCurrentUserParticipant && !IsActionBusy;
    public bool CanLeave => ReviewDetail != null && IsCurrentUserParticipant && !IsCurrentUserAuthor && !IsActionBusy;
    public bool HasCurrentUserVotedUp => GetCurrentUserVote() == SwarmVote.Up;
    public bool HasCurrentUserVotedDown => GetCurrentUserVote() == SwarmVote.Down;

    /// <summary>
    /// Sub-viewmodel for the Files Changed tab (version selector + file list).
    /// </summary>
    public CodeReviewFilesViewModel FilesVm { get; }

    /// <summary>
    /// Sub-viewmodel for comment threads (file-level + review-level).
    /// </summary>
    public CodeReviewThreadsViewModel ThreadsVm { get; }

    /// <summary>
    /// Whether this document is a reusable live preview or a pinned snapshot.
    /// </summary>
    public bool IsLivePreview { get; init; }


    public CodeReviewDocumentViewModel(
        ILogger logger,
        ICodeReviewService codeReviewService,
        ISwarmService swarmService,
        IDiffCoordinatorService diffCoordinator,
        IDiffToolProvider diffToolProvider,
        IApproveReviewDialogService approveReviewDialogService,
        IToolNavigationService? toolNavigationService = null)
    {
        _logger = logger;
        _codeReviewService = codeReviewService;
        _swarmService = swarmService;
        _diffCoordinator = diffCoordinator;
        _diffToolProvider = diffToolProvider;
        _approveReviewDialogService = approveReviewDialogService;
        _toolNavigationService = toolNavigationService ?? NoOpToolNavigationService.Instance;

        FilesVm = new CodeReviewFilesViewModel(logger, codeReviewService);
        ThreadsVm = new CodeReviewThreadsViewModel(logger, codeReviewService);
        ThreadsVm.SetRefreshCallback(RefreshThreadsAndDiffContextAsync);

        CanFloat = false;
        CanPin = false;
        CanDockAsDocument = true;

        this.WhenAnyValue(vm => vm.ReviewDetail)
            .Subscribe(detail =>
            {
                if (detail != null)
                {
                    Title = $"#{detail.ReviewId}";
                }
                RaiseActionProperties();
            });

        this.WhenAnyValue(vm => vm.IsActionBusy)
            .Subscribe(_ => RaiseActionProperties());

        this.WhenAnyValue(vm => vm.ActiveTabIndex)
            .Subscribe(tabIndex => _ = OnTabChangedAsync(tabIndex));

        FilesVm.WhenAnyValue(vm => vm.ActiveDiffRequest)
            .Where(req => req != null)
            .Subscribe(req => _ = ShowDiffForSelectedFileAsync(req!));

        FilesVm.WhenAnyValue(vm => vm.SelectedFile)
            .Subscribe(file => ThreadsVm.SetSelectedFile(file?.DepotPath));
    }

    /// <summary>
    /// Loads a review by ID. Called by the tool host when opening or previewing a review.
    /// </summary>
    public async Task LoadReviewAsync(int reviewId)
    {
        if (IsLoading) return;

        ReviewId = reviewId;
        Title = $"#{reviewId}";
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            if (_filesTabLoad is { IsCompleted: false } pendingFiles)
            {
                await pendingFiles;
            }

            CodeReviewDetail? detail = await _codeReviewService.GetReviewDetailAsync(reviewId);

            await RunOnUiThreadAsync(() =>
            {
                if (detail == null)
                {
                    ErrorMessage = $"Review #{reviewId} was not found.";
                    ReviewDetail = null;
                }
                else
                {
                    // Reset lazy-load gates so refresh reloads data for the active tab.
                    _isActivityLoaded = false;
                    _isFilesLoaded = false;

                    ReviewDetail = detail;
                    LastRefreshedUtc = DateTime.UtcNow;
                    FilesVm.Initialize(detail.ReviewId, detail.Versions);
                    FilesVm.SetThreads(detail.Threads);
                    ThreadsVm.Initialize(detail.ReviewId, detail.Threads);
                    RebuildTaskItems(detail.Threads);

                    // Extract a meaningful title from description first line
                    string desc = detail.Description;
                    int nl = desc.IndexOf('\n');
                    string shortTitle = nl > 0 ? desc[..nl].Trim() : desc.Trim();
                    if (shortTitle.Length > 60) shortTitle = shortTitle[..57] + "...";
                    Title = $"#{detail.ReviewId} {shortTitle}";
                }
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading review {ReviewId}", reviewId);
            ErrorMessage = $"Failed to load review #{reviewId}: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }

        // The user may have selected a tab before review detail was ready.
        await OnTabChangedAsync(ActiveTabIndex);
    }

    [ReactiveCommand]
    private async Task RefreshAsync()
    {
        if (ReviewId > 0)
        {
            await LoadReviewAsync(ReviewId);
        }
    }

    [ReactiveCommand]
    private void OpenInBrowser()
    {
        if (ReviewId > 0)
        {
            _swarmService.OpenReviewInBrowser(ReviewId);
        }
    }

    [ReactiveCommand]
    private async Task NavigateToUserAsync(string? userName)
    {
        if (string.IsNullOrWhiteSpace(userName)) return;
        await _toolNavigationService.ShowUserInUsersAsync(userName);
    }

    [ReactiveCommand]
    private async Task NavigateToActivityAsync(CodeReviewActivity? activity)
    {
        if (activity == null || ReviewId <= 0)
        {
            return;
        }

        CodeReviewThread? thread = FindActivityThread(activity);
        string? depotFile = thread?.FilePath;
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            depotFile = activity.FilePath;
        }

        if (string.IsNullOrWhiteSpace(depotFile))
        {
            return;
        }

        ActiveTabIndex = 2;
        await EnsureFilesTabLoadedAsync();

        if (!FilesVm.SelectFileByDepotPath(depotFile))
        {
            return;
        }

        if (FilesVm.ActiveDiffRequest is { } request)
        {
            await ShowDiffForSelectedFileAsync(request);
        }

        if (thread?.LineAnchor is { } anchor)
        {
            _diffToolProvider.EnsureDiffToolVisible();
            DiffDocumentViewModel? previewDoc = _diffToolProvider.GetPreviewDocument();
            if (previewDoc != null)
            {
                await previewDoc.ScrollToLineAndExpandCommentsAsync(anchor);
            }
        }
    }


    // ──────────────────────────────────────────────────────────────
    // Review state actions (Milestone 6)
    // ──────────────────────────────────────────────────────────────

    [ReactiveCommand]
    private async Task ApproveAsync()
    {
        B4U.ViewModels.Dialogs.ApproveReviewDialogResult? result =
            await _approveReviewDialogService.ShowApproveReviewDialogAsync(ReviewId);
        if (result?.Confirmed != true)
        {
            return;
        }

        await ExecuteReviewActionAsync("Approve",
            () => _codeReviewService.ApproveReviewAsync(ReviewId, result.Message));
    }

    [ReactiveCommand]
    private async Task RejectAsync()
    {
        await ExecuteReviewActionAsync("Reject",
            () => _codeReviewService.RejectReviewAsync(ReviewId));
    }

    [ReactiveCommand]
    private async Task RequestRevisionsAsync()
    {
        await ExecuteReviewActionAsync("Request Revisions",
            () => _codeReviewService.RequestRevisionsAsync(ReviewId));
    }

    [ReactiveCommand]
    private async Task ArchiveAsync()
    {
        await ExecuteReviewActionAsync("Archive",
            () => _codeReviewService.ArchiveReviewAsync(ReviewId));
    }

    [ReactiveCommand]
    private async Task VoteUpAsync()
    {
        string vote = HasCurrentUserVotedUp ? "clear" : "up";
        int? latestVersion = GetLatestVersionNumber();
        await ExecuteReviewActionAsync("Vote Up",
            () => _codeReviewService.VoteOnReviewAsync(ReviewId, vote, latestVersion));
    }

    [ReactiveCommand]
    private async Task VoteDownAsync()
    {
        string vote = HasCurrentUserVotedDown ? "clear" : "down";
        int? latestVersion = GetLatestVersionNumber();
        await ExecuteReviewActionAsync("Vote Down",
            () => _codeReviewService.VoteOnReviewAsync(ReviewId, vote, latestVersion));
    }

    [ReactiveCommand]
    private async Task JoinAsync()
    {
        await ExecuteReviewActionAsync("Join",
            () => _codeReviewService.JoinReviewAsync(ReviewId));
    }

    [ReactiveCommand]
    private async Task LeaveAsync()
    {
        await ExecuteReviewActionAsync("Leave",
            () => _codeReviewService.LeaveReviewAsync(ReviewId));
    }

    /// <summary>
    /// Executes a review action with busy guard, error handling, and auto-refresh on success.
    /// </summary>
    private async Task ExecuteReviewActionAsync(string actionName, Func<Task<bool>> action)
    {
        if (IsActionBusy || ReviewId <= 0) return;

        IsActionBusy = true;
        ActionErrorMessage = null;

        try
        {
            bool success = await action();
            if (success)
            {
                await LoadReviewAsync(ReviewId);
            }
            else
            {
                ActionErrorMessage = $"{actionName} failed. The server may have rejected the request.";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error executing {Action} on review {ReviewId}", actionName, ReviewId);
            ActionErrorMessage = $"{actionName} failed: {ex.Message}";
        }
        finally
        {
            IsActionBusy = false;
        }
    }

    private void RaiseActionProperties()
    {
        this.RaisePropertyChanged(nameof(CanApprove));
        this.RaisePropertyChanged(nameof(CanReject));
        this.RaisePropertyChanged(nameof(CanRequestRevisions));
        this.RaisePropertyChanged(nameof(CanArchive));
        this.RaisePropertyChanged(nameof(CanJoin));
        this.RaisePropertyChanged(nameof(CanLeave));
        this.RaisePropertyChanged(nameof(IsCurrentUserParticipant));
        this.RaisePropertyChanged(nameof(IsCurrentUserAuthor));
        this.RaisePropertyChanged(nameof(HasCurrentUserVotedUp));
        this.RaisePropertyChanged(nameof(HasCurrentUserVotedDown));
    }

    private SwarmVote GetCurrentUserVote()
    {
        if (ReviewDetail == null || string.IsNullOrWhiteSpace(_codeReviewService.CurrentUser))
        {
            return SwarmVote.None;
        }

        CodeReviewParticipant? participant = ReviewDetail.Participants.FirstOrDefault(p =>
            string.Equals(p.User, _codeReviewService.CurrentUser, StringComparison.OrdinalIgnoreCase));

        return participant?.Vote ?? SwarmVote.None;
    }

    private int? GetLatestVersionNumber()
    {
        return ReviewDetail?.Versions.Count > 0
            ? ReviewDetail.Versions[^1].VersionNumber
            : null;
    }

    /// <summary>
    /// Whether this document matches a given review ID (for reuse/dedup).
    /// </summary>
    public bool MatchesReviewId(int reviewId) => ReviewId == reviewId;

    public void Reset()
    {
        ReviewId = 0;
        ReviewDetail = null;
        ErrorMessage = null;
        ActionErrorMessage = null;
        Title = "Review";
        ActiveTabIndex = 0;
        Activities.Clear();
        TaskItems.Clear();
        FilesVm.Reset();
        ThreadsVm.Reset();
        _isActivityLoaded = false;
        _isFilesLoaded = false;
    }

    /// <summary>
    /// Rebuilds the flattened task items list from the current review threads.
    /// </summary>
    private void RebuildTaskItems(IReadOnlyList<CodeReviewThread> threads)
    {
        TaskItems.Clear();
        foreach (CodeReviewThread thread in threads)
        {
            if (thread.RootComment.TaskState != CommentTaskState.Comment)
            {
                TaskItems.Add(new TaskItem { Comment = thread.RootComment, Thread = thread });
            }
            foreach (CodeReviewComment reply in thread.Replies)
            {
                if (reply.TaskState != CommentTaskState.Comment)
                {
                    TaskItems.Add(new TaskItem { Comment = reply, Thread = thread });
                }
            }
        }
    }

    private Task OnTabChangedAsync(int tabIndex)
    {
        if (IsLoading || ReviewDetail?.ReviewId != ReviewId) return Task.CompletedTask;

        return tabIndex switch
        {
            1 when !_isActivityLoaded => LoadActivityAsync(),
            2 => EnsureFilesTabLoadedAsync(),
            _ => Task.CompletedTask
        };
    }

    private async Task LoadActivityAsync()
    {
        try
        {
            IReadOnlyList<CodeReviewActivity> activities =
                await _codeReviewService.GetReviewActivityAsync(ReviewId);

            await RunOnUiThreadAsync(() =>
            {
                Activities.Clear();
                foreach (CodeReviewActivity activity in activities)
                {
                    Activities.Add(activity);
                }
                _isActivityLoaded = true;
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading activity for review {ReviewId}", ReviewId);
        }
    }

    /// <summary>
    /// Runs an action on the UI thread. If already on the UI thread (e.g. in headless tests),
    /// executes inline to avoid deadlocks.
    /// </summary>
    private static Task RunOnUiThreadAsync(Action action)
    {
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }
        return Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(action).GetTask();
    }

    /// <summary>
    /// Lightweight refresh that re-fetches just the review detail and re-initializes threads.
    /// Preserves the current file selection so the user doesn't lose context.
    /// </summary>
    private async Task RefreshThreadsOnlyAsync(bool initializeMissingFileVersions = false)
    {
        if (ReviewId <= 0) return;

        try
        {
            CodeReviewDetail? detail = await _codeReviewService.GetReviewDetailAsync(ReviewId);
            if (detail != null)
            {
                await RunOnUiThreadAsync(() =>
                {
                    string? currentFile = ThreadsVm.SelectedFilePath;
                    ReviewDetail = detail;
                    if (initializeMissingFileVersions && FilesVm.Versions.Count == 0 && detail.Versions.Count > 0)
                    {
                        FilesVm.Initialize(detail.ReviewId, detail.Versions);
                    }
                    FilesVm.SetThreads(detail.Threads);
                    ThreadsVm.Initialize(detail.ReviewId, detail.Threads);
                    if (currentFile != null)
                    {
                        ThreadsVm.SetSelectedFile(currentFile);
                    }
                    FilesVm.UpdateCommentCounts(detail.Threads);
                    RebuildTaskItems(detail.Threads);
                });
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error refreshing threads for review {ReviewId}", ReviewId);
        }
    }

    private async Task LoadFilesTabAsync()
    {
        await RefreshThreadsOnlyAsync(initializeMissingFileVersions: true);
        await FilesVm.LoadFilesAsync();
        // Swarm can briefly return an empty listing for a newly created review.
        _isFilesLoaded = FilesVm.ErrorMessage == null && FilesVm.Files.Count > 0 && FilesVm.Versions.Count > 0;
    }

    private Task EnsureFilesTabLoadedAsync()
    {
        if (_isFilesLoaded)
        {
            return Task.CompletedTask;
        }

        if (_filesTabLoad is not { IsCompleted: false })
        {
            _filesTabLoad = LoadFilesTabAsync();
        }

        return _filesTabLoad;
    }

    private CodeReviewThread? FindActivityThread(CodeReviewActivity activity)
    {
        IReadOnlyList<CodeReviewThread> threads = ReviewDetail?.Threads ?? [];
        if (activity.CommentId.HasValue)
        {
            CodeReviewThread? byCommentId = threads.FirstOrDefault(thread =>
                thread.RootComment.CommentId == activity.CommentId.Value ||
                thread.Replies.Any(reply => reply.CommentId == activity.CommentId.Value));
            if (byCommentId != null)
            {
                return byCommentId;
            }
        }

        if (!string.IsNullOrWhiteSpace(activity.FilePath))
        {
            return threads.FirstOrDefault(thread =>
                string.Equals(thread.FilePath, activity.FilePath, StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }

    private async Task ShowDiffForSelectedFileAsync(DiffRequest request)
    {
        try
        {
            // Ensure the threads VM has the correct file selected before we attach
            // review context — the SelectedFile WhenAnyValue subscription may not
            // have fired yet when ActiveDiffRequest triggers this method.
            string? depotFile = FilesVm.SelectedFile?.DepotPath;
            if (!string.IsNullOrEmpty(depotFile))
            {
                ThreadsVm.SetSelectedFile(depotFile);
            }

            await _diffCoordinator.ShowDiffRequestAsync(request, usePreviewTab: true);
            AttachReviewContextToPreviewDiff();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing diff for review file");
        }
    }

    /// <summary>
    /// Attaches review context to the active diff preview document so it can show
    /// comment indicators and a line-click composer.
    /// </summary>
    private void AttachReviewContextToPreviewDiff()
    {
        DiffDocumentViewModel? previewDoc = _diffToolProvider.GetPreviewDocument();
        if (previewDoc == null || ReviewId <= 0) return;

        string? depotFile = FilesVm.SelectedFile?.DepotPath;
        if (string.IsNullOrEmpty(depotFile)) return;

        var fileThreads = ThreadsVm.FileThreads.ToList();
        CodeReviewVersionPair? versionPair = FilesVm.ActiveVersionPair;

        var context = new DiffReviewContext
        {
            ReviewId = ReviewId,
            DepotFile = depotFile,
            Version = versionPair?.ToVersion ?? ThreadsVm.SelectedVersion,
            FileThreads = fileThreads,
            PostCommentAsync = async (body, anchor) =>
            {
                int? commentVersion = anchor?.Side == CodeReviewLineSide.Left
                    ? versionPair?.FromVersion
                    : versionPair?.ToVersion ?? ThreadsVm.SelectedVersion;

                return await _codeReviewService.PostFileCommentAsync(
                    ReviewId,
                    body,
                    depotFile,
                    anchor?.Line,
                    commentVersion,
                    anchor?.Side ?? CodeReviewLineSide.Right,
                    anchor == null ? null : previewDoc.BuildSwarmCommentContextContent(anchor.Value));
            },
            RefreshAsync = async () =>
            {
                await RefreshThreadsOnlyAsync();
                AttachReviewContextToPreviewDiff();
            },
            ReplyToCommentAsync = (parentCommentId, body) =>
                _codeReviewService.ReplyToCommentAsync(ReviewId, parentCommentId, body),
            EditCommentAsync = (commentId, body) =>
                _codeReviewService.EditCommentAsync(commentId, body),
            ToggleReactionAsync = async (comment, emoji, removeExisting) =>
                await ThreadsVm.ToggleReactionAsync(comment, emoji, removeExisting),
            NavigateToCommentLineAsync = async (anchor) =>
            {
                _diffToolProvider.EnsureDiffToolVisible();
                DiffDocumentViewModel? doc = _diffToolProvider.GetPreviewDocument();
                if (doc != null)
                {
                    await doc.ScrollToLineAndExpandCommentsAsync(anchor);
                }
            }
        };

        previewDoc.SetReviewContext(context);

        ThreadsVm.SetNavigateToCommentLineCallback(context.NavigateToCommentLineAsync);
    }

    private async Task RefreshThreadsAndDiffContextAsync()
    {
        await RefreshThreadsOnlyAsync();
        AttachReviewContextToPreviewDiff();
    }

    private sealed class NoOpToolNavigationService : IToolNavigationService
    {
        public static NoOpToolNavigationService Instance { get; } = new();

        public Task ShowInNavigatorAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInHistoryAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInRevisionGraphAsync(string depotFile) => Task.CompletedTask;
        public Task ShowUserInHistoryAsync(string user) => Task.CompletedTask;
        public Task ShowUserInWorkspacesAsync(string user) => Task.CompletedTask;
        public Task ShowUserInUsersAsync(string user) => Task.CompletedTask;
        public Task ShowWorkspaceDetailsAsync(string workspace) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(B4U.Perforce.Records.ChangeRecord changeRecord, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeByIdAsync(long changeId) => Task.CompletedTask;
        public Task ShowBlameAsync(B4U.Perforce.Models.BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }

}
