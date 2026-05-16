using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Models.CodeReview;
using B4U.Services.Base;

namespace B4U.ViewModels.Tools.CodeReview;

/// <summary>
/// Sub-viewmodel for displaying comment threads. Filters threads by selected file
/// and exposes review-level threads separately. Supports comment creation, replies,
/// editing, deletion, and task state toggling.
/// Owned by <see cref="CodeReviewDocumentViewModel"/>.
/// </summary>
public partial class CodeReviewThreadsViewModel : ReactiveObject
{
    private readonly ILogger _logger;
    private readonly ICodeReviewService _codeReviewService;
    private Func<Task>? _refreshThreadsAsync;
    private Func<CodeReviewLineAnchor, Task>? _navigateToCommentLineAsync;

    [Reactive] private int _reviewId;
    [Reactive] private string? _selectedFilePath;
    [Reactive] private bool _isComposerOpen;
    [Reactive] private string _composerBody = string.Empty;
    [Reactive] private int? _replyToCommentId;
    [Reactive] private int? _editingCommentId;
    [Reactive] private bool _isBusy;
    [Reactive] private bool _isFileComposerOpen;
    [Reactive] private string _fileComposerBody = string.Empty;
    [Reactive] private int? _selectedVersion;

    /// <summary>
    /// True when the open composer is targeting a specific parent comment as a reply.
    /// </summary>
    public bool IsInlineReplyComposerOpen => IsComposerOpen && ReplyToCommentId.HasValue;

    /// <summary>
    /// True when the composer is open for standalone modes (new review comment or edit).
    /// </summary>
    public bool IsStandaloneComposerOpen => IsComposerOpen && !ReplyToCommentId.HasValue;

    /// <summary>
    /// True when the bottom composer should be shown for a new standalone comment.
    /// </summary>
    public bool IsBottomComposerOpen => IsComposerOpen && !ReplyToCommentId.HasValue && !EditingCommentId.HasValue;

    /// <summary>
    /// Active comment id for inline reply or edit composer rendering.
    /// </summary>
    public int? ActiveInlineComposerCommentId => ReplyToCommentId ?? EditingCommentId;

    /// <summary>
    /// All threads for the review (set by parent document VM after loading).
    /// </summary>
    private IReadOnlyList<CodeReviewThread> _allThreads = [];

    /// <summary>
    /// Threads anchored to the currently selected file.
    /// </summary>
    public ObservableCollection<CodeReviewThread> FileThreads { get; } = new();

    /// <summary>
    /// Review-level and description-level threads (no file anchor).
    /// </summary>
    public ObservableCollection<CodeReviewThread> ReviewThreads { get; } = new();

    public CodeReviewThreadsViewModel(ILogger logger, ICodeReviewService codeReviewService)
    {
        _logger = logger;
        _codeReviewService = codeReviewService;

        this.WhenAnyValue(vm => vm.SelectedFilePath)
            .Subscribe(_ => RefreshFileThreads());
    }

    /// <summary>
    /// Sets the callback used to re-fetch threads from the server after mutations.
    /// Called by the parent document VM.
    /// </summary>
    public void SetRefreshCallback(Func<Task> refreshThreadsAsync)
    {
        _refreshThreadsAsync = refreshThreadsAsync;
    }

    /// <summary>
    /// Sets the callback used to navigate the diff view to a comment line.
    /// Called by the parent document VM after attaching review context.
    /// </summary>
    public void SetNavigateToCommentLineCallback(Func<CodeReviewLineAnchor, Task>? callback)
    {
        _navigateToCommentLineAsync = callback;
    }

    /// <summary>
    /// Navigates the diff view to the line of the given thread and opens the comment overlay.
    /// </summary>
    public async Task NavigateToCommentLineAsync(CodeReviewThread thread)
    {
        if (thread.LineAnchor is not { } anchor || _navigateToCommentLineAsync == null) return;

        try
        {
            await _navigateToCommentLineAsync(anchor);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error navigating to comment at {Side} line {Line}", anchor.Side, anchor.Line);
        }
    }

    /// <summary>
    /// Initializes with all threads from the loaded review detail.
    /// </summary>
    public void Initialize(int reviewId, IReadOnlyList<CodeReviewThread> threads)
    {
        ReviewId = reviewId;
        _allThreads = threads;

        ReviewThreads.Clear();
        foreach (CodeReviewThread thread in threads.Where(t => t.IsReviewLevel || t.IsDescriptionComment))
        {
            ReviewThreads.Add(thread);
        }

        RefreshFileThreads();
    }

    /// <summary>
    /// Updates the selected file path (called when file selection changes in the files VM).
    /// </summary>
    public void SetSelectedFile(string? depotPath)
    {
        SelectedFilePath = depotPath;
        CloseFileComposer();
    }

    /// <summary>
    /// Sets the active version number for file comments (from the version selector).
    /// </summary>
    public void SetSelectedVersion(int? version)
    {
        SelectedVersion = version;
    }

    /// <summary>
    /// Opens the composer for a new review-level comment.
    /// </summary>
    [ReactiveCommand]
    private void OpenReviewComposer()
    {
        ReplyToCommentId = null;
        EditingCommentId = null;
        ComposerBody = string.Empty;
        IsComposerOpen = true;
        RaiseComposerModePropertiesChanged();
    }

    /// <summary>
    /// Opens the composer to reply to a specific comment.
    /// </summary>
    [ReactiveCommand]
    private void OpenReplyComposer(int commentId)
    {
        ReplyToCommentId = commentId;
        EditingCommentId = null;
        ComposerBody = string.Empty;
        IsComposerOpen = true;
        RaiseComposerModePropertiesChanged();
    }

    /// <summary>
    /// Opens the composer for editing an existing comment.
    /// </summary>
    public void BeginEditComment(CodeReviewComment comment)
    {
        EditingCommentId = comment.CommentId;
        ReplyToCommentId = null;
        ComposerBody = comment.Body;
        IsComposerOpen = true;
        RaiseComposerModePropertiesChanged();
    }

    /// <summary>
    /// Submits the composer content (new comment, reply, or edit).
    /// </summary>
    [ReactiveCommand]
    private async Task SubmitCommentAsync()
    {
        if (string.IsNullOrWhiteSpace(ComposerBody) || IsBusy) return;

        IsBusy = true;
        try
        {
            if (EditingCommentId.HasValue)
            {
                bool success = await _codeReviewService.EditCommentAsync(EditingCommentId.Value, ComposerBody.Trim());
                if (!success)
                {
                    _logger.Warning("Failed to edit comment {CommentId}", EditingCommentId.Value);
                    return;
                }
            }
            else if (ReplyToCommentId.HasValue)
            {
                CodeReviewComment? reply = await _codeReviewService.ReplyToCommentAsync(
                    ReviewId, ReplyToCommentId.Value, ComposerBody.Trim());
                if (reply == null)
                {
                    _logger.Warning("Failed to reply to comment {CommentId}", ReplyToCommentId.Value);
                    return;
                }
            }
            else
            {
                CodeReviewComment? comment = await _codeReviewService.PostReviewCommentAsync(
                    ReviewId, ComposerBody.Trim());
                if (comment == null)
                {
                    _logger.Warning("Failed to post review comment for review {ReviewId}", ReviewId);
                    return;
                }
            }

            CloseComposer();
            await RefreshAfterMutationAsync();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error submitting comment");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Deletes a comment by ID.
    /// </summary>
    public async Task DeleteCommentAsync(int commentId)
    {
        if (IsBusy) return;

        IsBusy = true;
        try
        {
            bool success = await _codeReviewService.DeleteCommentAsync(commentId);
            if (!success)
            {
                _logger.Warning("Failed to delete comment {CommentId}", commentId);
            }
            else
            {
                await RefreshAfterMutationAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting comment {CommentId}", commentId);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Toggles a reaction on a comment for the current user.
    /// If the user already reacted with this emoji, removes it; otherwise adds it.
    /// </summary>
    public async Task ToggleReactionAsync(CodeReviewComment comment, string emoji, bool? removeExisting = null)
    {
        if (IsBusy || string.IsNullOrEmpty(emoji)) return;

        IsBusy = true;
        try
        {
            CommentReaction? existing = comment.Reactions
                .FirstOrDefault(r => string.Equals(r.Emoji, emoji, StringComparison.OrdinalIgnoreCase))
                ?? comment.Reactions.FirstOrDefault(r => string.Equals(
                    r.ImageCode,
                    ReactionEmojis.ToImageCode(emoji),
                    StringComparison.OrdinalIgnoreCase));
            bool alreadyReacted = removeExisting ?? IsCurrentUserReaction(existing);
            string reactionEmoji = alreadyReacted && existing != null ? existing.Emoji : emoji;

            bool success = alreadyReacted
                ? await _codeReviewService.RemoveReactionAsync(comment.CommentId, reactionEmoji)
                : await _codeReviewService.AddReactionAsync(comment.CommentId, reactionEmoji);

            if (!success)
            {
                _logger.Warning("Failed to toggle {Emoji} reaction for comment {CommentId}", emoji, comment.CommentId);
            }
            else
            {
                await RefreshAfterMutationAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error toggling {Emoji} reaction for comment {CommentId}", emoji, comment.CommentId);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool IsCurrentUserReaction(CommentReaction? reaction)
    {
        if (reaction == null)
        {
            return false;
        }

        if (reaction.HasCurrentUser)
        {
            return true;
        }

        string? currentUser = _codeReviewService.CurrentUser;
        return !string.IsNullOrWhiteSpace(currentUser)
            && reaction.Users.Any(user => IsSameUser(user, currentUser));
    }

    private static bool IsSameUser(string reactionUser, string currentUser)
    {
        static string Normalize(string value)
        {
            string trimmed = value.Trim();
            int slash = trimmed.LastIndexOf('\\');
            if (slash >= 0 && slash < trimmed.Length - 1)
            {
                trimmed = trimmed[(slash + 1)..];
            }

            int at = trimmed.IndexOf('@');
            if (at > 0)
            {
                trimmed = trimmed[..at];
            }

            return trimmed;
        }

        return string.Equals(reactionUser, currentUser, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Normalize(reactionUser), Normalize(currentUser), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Toggles the task state of a comment to the next logical state.
    /// </summary>
    public async Task ToggleTaskStateAsync(CodeReviewComment comment)
    {
        CommentTaskState nextState = comment.TaskState switch
        {
            CommentTaskState.Comment => CommentTaskState.Open,
            CommentTaskState.Open => CommentTaskState.Addressed,
            CommentTaskState.Addressed => CommentTaskState.Verified,
            CommentTaskState.Verified => CommentTaskState.Open,
            _ => CommentTaskState.Open
        };

        await SetTaskStateAsync(comment.CommentId, nextState);
    }

    /// <summary>
    /// Sets a specific task state on a comment. Used by the task list for targeted transitions.
    /// </summary>
    public async Task SetTaskStateAsync(int commentId, CommentTaskState newState)
    {
        if (IsBusy) return;

        IsBusy = true;
        try
        {
            bool success = await _codeReviewService.UpdateTaskStateAsync(commentId, newState);
            if (!success)
            {
                _logger.Warning("Failed to update task state for comment {CommentId}", commentId);
            }
            else
            {
                await RefreshAfterMutationAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error setting task state for comment {CommentId}", commentId);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [ReactiveCommand]
    private void CloseComposer()
    {
        IsComposerOpen = false;
        ComposerBody = string.Empty;
        ReplyToCommentId = null;
        EditingCommentId = null;
        RaiseComposerModePropertiesChanged();
    }

    /// <summary>
    /// Opens the file-level comment composer for the currently selected file.
    /// </summary>
    [ReactiveCommand]
    private void OpenFileComposer()
    {
        if (string.IsNullOrEmpty(SelectedFilePath)) return;
        FileComposerBody = string.Empty;
        IsFileComposerOpen = true;
    }

    /// <summary>
    /// Submits the file comment composer content as a file-anchored comment.
    /// </summary>
    [ReactiveCommand]
    private async Task SubmitFileCommentAsync()
    {
        if (string.IsNullOrWhiteSpace(FileComposerBody) || string.IsNullOrEmpty(SelectedFilePath) || IsBusy) return;

        IsBusy = true;
        try
        {
            CodeReviewComment? comment = await _codeReviewService.PostFileCommentAsync(
                ReviewId, FileComposerBody.Trim(), SelectedFilePath, rightLine: null, version: SelectedVersion);
            if (comment == null)
            {
                _logger.Warning("Failed to post file comment for review {ReviewId} on {File}", ReviewId, SelectedFilePath);
                return;
            }

            CloseFileComposer();
            await RefreshAfterMutationAsync();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error submitting file comment");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [ReactiveCommand]
    private void CloseFileComposer()
    {
        IsFileComposerOpen = false;
        FileComposerBody = string.Empty;
    }

    public void Reset()
    {
        ReviewId = 0;
        _allThreads = [];
        FileThreads.Clear();
        ReviewThreads.Clear();
        SelectedFilePath = null;
        SelectedVersion = null;
        _navigateToCommentLineAsync = null;
        CloseComposer();
        CloseFileComposer();
    }

    /// <summary>
    /// Re-fetches threads from the server after a comment mutation.
    /// </summary>
    private async Task RefreshAfterMutationAsync()
    {
        if (_refreshThreadsAsync != null)
        {
            try
            {
                await _refreshThreadsAsync();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error refreshing threads after comment mutation");
            }
        }
    }

    private void RefreshFileThreads()
    {
        FileThreads.Clear();

        if (string.IsNullOrEmpty(SelectedFilePath))
            return;

        var matched = _allThreads
            .Where(t => string.Equals(t.FilePath, SelectedFilePath, StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.DisplayLine ?? int.MaxValue)
            .ThenBy(t => t.RootComment.CreatedUtc);

        foreach (CodeReviewThread thread in matched)
        {
            FileThreads.Add(thread);
        }
    }

    private void RaiseComposerModePropertiesChanged()
    {
        this.RaisePropertyChanged(nameof(IsInlineReplyComposerOpen));
        this.RaisePropertyChanged(nameof(IsStandaloneComposerOpen));
        this.RaisePropertyChanged(nameof(IsBottomComposerOpen));
        this.RaisePropertyChanged(nameof(ActiveInlineComposerCommentId));
    }
}
