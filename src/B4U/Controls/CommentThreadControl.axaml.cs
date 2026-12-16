using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using B4U.Models.CodeReview;
using ReactiveUI;

namespace B4U.Controls;

/// <summary>
/// Reusable control for rendering a single Swarm comment thread (root comment + replies).
/// Supports optional features: reaction badges/picker, reply button, task badge,
/// user navigation, and click-to-navigate.
/// Used by both CodeReviewDocumentView (file/review threads) and DiffCommentDrawerView.
/// </summary>
public partial class CommentThreadControl : UserControl
{
    /// <summary>
    /// The comment thread to render.
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, CodeReviewThread?> ThreadProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, CodeReviewThread?>(
            nameof(Thread),
            o => o.Thread,
            (o, v) => o.Thread = v);

    private CodeReviewThread? _thread;

    public CodeReviewThread? Thread
    {
        get => _thread;
        set
        {
            SetAndRaise(ThreadProperty, ref _thread, value);
            NestedReplies = BuildNestedReplies(value);
            UpdateComposerVisibilityState();
        }
    }

    /// <summary>
    /// Tree of replies rooted at <see cref="Thread"/>.RootComment.
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, IReadOnlyList<CommentNode>> NestedRepliesProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, IReadOnlyList<CommentNode>>(
            nameof(NestedReplies),
            o => o.NestedReplies);

    private IReadOnlyList<CommentNode> _nestedReplies = [];

    public IReadOnlyList<CommentNode> NestedReplies
    {
        get => _nestedReplies;
        private set => SetAndRaise(NestedRepliesProperty, ref _nestedReplies, value);
    }

    /// <summary>
    /// Whether to show interactive reaction badges and the reaction picker flyout.
    /// When false, only static reaction counts are shown.
    /// </summary>
    public static readonly StyledProperty<bool> ShowReactionsProperty =
        AvaloniaProperty.Register<CommentThreadControl, bool>(nameof(ShowReactions), defaultValue: false);

    public bool ShowReactions
    {
        get => GetValue(ShowReactionsProperty);
        set => SetValue(ShowReactionsProperty, value);
    }

    /// <summary>
    /// Whether to show the Reply button below the thread.
    /// </summary>
    public static readonly StyledProperty<bool> ShowReplyButtonProperty =
        AvaloniaProperty.Register<CommentThreadControl, bool>(nameof(ShowReplyButton), defaultValue: false);

    public bool ShowReplyButton
    {
        get => GetValue(ShowReplyButtonProperty);
        set => SetValue(ShowReplyButtonProperty, value);
    }

    /// <summary>
    /// Whether to show task badges on threads with unresolved tasks.
    /// </summary>
    public static readonly StyledProperty<bool> ShowTaskBadgeProperty =
        AvaloniaProperty.Register<CommentThreadControl, bool>(nameof(ShowTaskBadge), defaultValue: false);

    public bool ShowTaskBadge
    {
        get => GetValue(ShowTaskBadgeProperty);
        set => SetValue(ShowTaskBadgeProperty, value);
    }

    /// <summary>
    /// Whether to show the line number badge for file-anchored threads.
    /// </summary>
    public static readonly StyledProperty<bool> ShowLineBadgeProperty =
        AvaloniaProperty.Register<CommentThreadControl, bool>(nameof(ShowLineBadge), defaultValue: false);

    public bool ShowLineBadge
    {
        get => GetValue(ShowLineBadgeProperty);
        set => SetValue(ShowLineBadgeProperty, value);
    }

    /// <summary>
    /// Whether to show edit/delete actions for comments owned by the current user.
    /// </summary>
    public static readonly StyledProperty<bool> ShowCommentActionsProperty =
        AvaloniaProperty.Register<CommentThreadControl, bool>(nameof(ShowCommentActions), defaultValue: false);

    public bool ShowCommentActions
    {
        get => GetValue(ShowCommentActionsProperty);
        set => SetValue(ShowCommentActionsProperty, value);
    }

    /// <summary>
    /// Whether delete actions should be shown for owned comments.
    /// </summary>
    public static readonly StyledProperty<bool> ShowDeleteActionsProperty =
        AvaloniaProperty.Register<CommentThreadControl, bool>(nameof(ShowDeleteActions), defaultValue: false);

    public bool ShowDeleteActions
    {
        get => GetValue(ShowDeleteActionsProperty);
        set => SetValue(ShowDeleteActionsProperty, value);
    }

    /// <summary>
    /// Command to invoke when a comment Reply button is clicked.
    /// CommandParameter is the parent comment ID (int).
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, ICommand?> ReplyCommandProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, ICommand?>(
            nameof(ReplyCommand),
            o => o.ReplyCommand,
            (o, v) => o.ReplyCommand = v);

    private ICommand? _replyCommand;

    public ICommand? ReplyCommand
    {
        get => _replyCommand;
        set => SetAndRaise(ReplyCommandProperty, ref _replyCommand, value);
    }

    /// <summary>
    /// Command to invoke when a user name is clicked. CommandParameter is the username (string).
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, ICommand?> NavigateToUserCommandProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, ICommand?>(
            nameof(NavigateToUserCommand),
            o => o.NavigateToUserCommand,
            (o, v) => o.NavigateToUserCommand = v);

    private ICommand? _navigateToUserCommand;

    public ICommand? NavigateToUserCommand
    {
        get => _navigateToUserCommand;
        set => SetAndRaise(NavigateToUserCommandProperty, ref _navigateToUserCommand, value);
    }

    /// <summary>
    /// The comment id under which an inline composer should be shown.
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, int?> ActiveComposerCommentIdProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, int?>(
            nameof(ActiveComposerCommentId),
            o => o.ActiveComposerCommentId,
            (o, v) => o.ActiveComposerCommentId = v);

    private int? _activeComposerCommentId;

    public int? ActiveComposerCommentId
    {
        get => _activeComposerCommentId;
        set
        {
            if (SetAndRaise(ActiveComposerCommentIdProperty, ref _activeComposerCommentId, value))
            {
                UpdateComposerVisibilityState();
            }
        }
    }

    /// <summary>
    /// The comment id currently being edited inline. When set, that comment body is hidden and
    /// replaced by the inline composer.
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, int?> ActiveEditingCommentIdProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, int?>(
            nameof(ActiveEditingCommentId),
            o => o.ActiveEditingCommentId,
            (o, v) => o.ActiveEditingCommentId = v);

    private int? _activeEditingCommentId;

    public int? ActiveEditingCommentId
    {
        get => _activeEditingCommentId;
        set
        {
            if (SetAndRaise(ActiveEditingCommentIdProperty, ref _activeEditingCommentId, value))
            {
                UpdateComposerVisibilityState();
            }
        }
    }

    /// <summary>
    /// Context object passed into <see cref="InlineComposerTemplate"/>.
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, object?> InlineComposerContextProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, object?>(
            nameof(InlineComposerContext),
            o => o.InlineComposerContext,
            (o, v) => o.InlineComposerContext = v);

    private object? _inlineComposerContext;

    public object? InlineComposerContext
    {
        get => _inlineComposerContext;
        set => SetAndRaise(InlineComposerContextProperty, ref _inlineComposerContext, value);
    }

    /// <summary>
    /// Template used to render the inline composer.
    /// </summary>
    public static readonly StyledProperty<IDataTemplate?> InlineComposerTemplateProperty =
        AvaloniaProperty.Register<CommentThreadControl, IDataTemplate?>(nameof(InlineComposerTemplate));

    public IDataTemplate? InlineComposerTemplate
    {
        get => GetValue(InlineComposerTemplateProperty);
        set => SetValue(InlineComposerTemplateProperty, value);
    }

    /// <summary>
    /// Whether the thread root comment is the active inline composer target.
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, bool> IsRootComposerVisibleProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, bool>(
            nameof(IsRootComposerVisible),
            o => o.IsRootComposerVisible);

    private bool _isRootComposerVisible;

    public bool IsRootComposerVisible
    {
        get => _isRootComposerVisible;
        private set => SetAndRaise(IsRootComposerVisibleProperty, ref _isRootComposerVisible, value);
    }

    /// <summary>
    /// Whether to render the root comment content. Hidden while editing the root comment inline.
    /// </summary>
    public static readonly DirectProperty<CommentThreadControl, bool> IsRootCommentVisibleProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, bool>(
            nameof(IsRootCommentVisible),
            o => o.IsRootCommentVisible);

    private bool _isRootCommentVisible = true;

    public bool IsRootCommentVisible
    {
        get => _isRootCommentVisible;
        private set => SetAndRaise(IsRootCommentVisibleProperty, ref _isRootCommentVisible, value);
    }

    /// <summary>
    /// Raised when a reaction badge is toggled. EventArgs carries the comment and emoji.
    /// </summary>
    public event EventHandler<ReactionEventArgs>? ReactionToggled;

    /// <summary>
    /// Raised when a reaction is picked from the flyout. EventArgs carries the comment and emoji.
    /// </summary>
    public event EventHandler<ReactionEventArgs>? ReactionPicked;

    /// <summary>
    /// Raised when the user requests editing an owned comment.
    /// </summary>
    public event EventHandler<CommentEventArgs>? EditRequested;

    /// <summary>
    /// Raised when the user requests deleting an owned comment.
    /// </summary>
    public event EventHandler<CommentEventArgs>? DeleteRequested;

    public static readonly DirectProperty<CommentThreadControl, string> ReactionPickerSearchQueryProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, string>(
            nameof(ReactionPickerSearchQuery),
            o => o.ReactionPickerSearchQuery,
            (o, v) => o.ReactionPickerSearchQuery = v);

    private string _reactionPickerSearchQuery = string.Empty;

    public string ReactionPickerSearchQuery
    {
        get => _reactionPickerSearchQuery;
        set
        {
            SetAndRaise(ReactionPickerSearchQueryProperty, ref _reactionPickerSearchQuery, value);
            ReactionPickerCurrentPage = 1;
            UpdateReactionPickerFilter();
        }
    }

    public static readonly DirectProperty<CommentThreadControl, int> ReactionPickerCurrentPageProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, int>(
            nameof(ReactionPickerCurrentPage),
            o => o.ReactionPickerCurrentPage,
            (o, v) => o.ReactionPickerCurrentPage = v);

    private int _reactionPickerCurrentPage = 1;

    public int ReactionPickerCurrentPage
    {
        get => _reactionPickerCurrentPage;
        set
        {
            SetAndRaise(ReactionPickerCurrentPageProperty, ref _reactionPickerCurrentPage, Math.Max(1, value));
            UpdatePagedReactionPickerEmojis();
        }
    }

    public static readonly DirectProperty<CommentThreadControl, int> ReactionPickerPageSizeProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, int>(
            nameof(ReactionPickerPageSize),
            o => o.ReactionPickerPageSize,
            (o, v) => o.ReactionPickerPageSize = v);

    private int _reactionPickerPageSize = 48;

    public int ReactionPickerPageSize
    {
        get => _reactionPickerPageSize;
        set
        {
            SetAndRaise(ReactionPickerPageSizeProperty, ref _reactionPickerPageSize, Math.Max(1, value));
            ReactionPickerCurrentPage = 1;
            UpdatePagedReactionPickerEmojis();
        }
    }

    public static readonly DirectProperty<CommentThreadControl, int> ReactionPickerTotalCountProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, int>(
            nameof(ReactionPickerTotalCount),
            o => o.ReactionPickerTotalCount);

    private int _reactionPickerTotalCount;

    public int ReactionPickerTotalCount
    {
        get => _reactionPickerTotalCount;
        private set => SetAndRaise(ReactionPickerTotalCountProperty, ref _reactionPickerTotalCount, value);
    }

    public static readonly DirectProperty<CommentThreadControl, bool> IsReactionPickerLoadingProperty =
        AvaloniaProperty.RegisterDirect<CommentThreadControl, bool>(
            nameof(IsReactionPickerLoading),
            o => o.IsReactionPickerLoading);

    private bool _isReactionPickerLoading;

    public bool IsReactionPickerLoading
    {
        get => _isReactionPickerLoading;
        private set => SetAndRaise(IsReactionPickerLoadingProperty, ref _isReactionPickerLoading, value);
    }

    /// <summary>
    /// Visible page of emoji picker entries.
    /// </summary>
    public ObservableCollection<ReactionPickerEmoji> PagedReactionPickerEmojis { get; } = new();

    public ICommand LoadReactionPickerPageCommand { get; }

    private readonly List<ReactionPickerEmoji> _allReactionPickerEmojis = [];
    private readonly List<ReactionPickerEmoji> _filteredReactionPickerEmojis = [];
    private bool _hasLoadedReactionPickerEmojis;

    public CommentThreadControl()
    {
        // Custom control command wiring remains here until comment thread actions move out of code-behind.
        LoadReactionPickerPageCommand = ReactiveCommand.Create<int>(LoadReactionPickerPage);
        InitializeComponent();
        foreach (ReactionPickerEmoji emoji in ReactionEmojis.FallbackPickerEmojis)
        {
            _allReactionPickerEmojis.Add(emoji);
        }
        UpdateReactionPickerFilter();
    }

    private void OnReactionBadgeClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string emoji } btn) return;

        CodeReviewComment? comment = FindCommentFromDataContext(btn);
        if (comment == null) return;

        bool hasCurrentUserReaction = btn.DataContext is CommentReaction reaction && reaction.HasCurrentUser;
        ReactionToggled?.Invoke(this, new ReactionEventArgs(comment, emoji, hasCurrentUserReaction));
        e.Handled = true;
    }

    private void OnReactionPickerItemClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string emoji } btn) return;

        CodeReviewComment? comment = FindCommentFromDataContext(btn);
        if (comment == null) return;

        ReactionPicked?.Invoke(this, new ReactionEventArgs(comment, emoji, hasCurrentUserReaction: false));
        e.Handled = true;
    }

    private async void OnReactionPickerOpened(object? sender, EventArgs e)
    {
        if (_hasLoadedReactionPickerEmojis || IsReactionPickerLoading)
        {
            return;
        }

        IsReactionPickerLoading = true;
        try
        {
            IReadOnlyList<ReactionPickerEmoji> emojis = await ReactionEmojiRegistry.GetPickerEmojisAsync().ConfigureAwait(true);
            _allReactionPickerEmojis.Clear();
            _allReactionPickerEmojis.AddRange(emojis);
            _hasLoadedReactionPickerEmojis = true;
            UpdateReactionPickerFilter();
        }
        finally
        {
            IsReactionPickerLoading = false;
        }
    }

    private void OnEditCommentClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control control) return;

        CodeReviewComment? comment = FindCommentFromDataContext(control);
        if (comment == null) return;

        EditRequested?.Invoke(this, new CommentEventArgs(comment));
        e.Handled = true;
    }

    private void OnDeleteCommentClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control control) return;

        CodeReviewComment? comment = FindCommentFromDataContext(control);
        if (comment == null) return;

        DeleteRequested?.Invoke(this, new CommentEventArgs(comment));
        e.Handled = true;
    }

    private void LoadReactionPickerPage(int pageNumber)
    {
        ReactionPickerCurrentPage = pageNumber;
    }

    private void UpdateReactionPickerFilter()
    {
        _filteredReactionPickerEmojis.Clear();
        string query = ReactionPickerSearchQuery.Trim();

        foreach (ReactionPickerEmoji emoji in _allReactionPickerEmojis)
        {
            if (string.IsNullOrWhiteSpace(query) ||
                emoji.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                emoji.Emoji.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                emoji.ImageCode.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                _filteredReactionPickerEmojis.Add(emoji);
            }
        }

        ReactionPickerTotalCount = _filteredReactionPickerEmojis.Count;
        UpdatePagedReactionPickerEmojis();
    }

    private void UpdatePagedReactionPickerEmojis()
    {
        PagedReactionPickerEmojis.Clear();

        int totalPages = Math.Max(1, (int)Math.Ceiling((double)Math.Max(ReactionPickerTotalCount, 1) / ReactionPickerPageSize));
        if (ReactionPickerCurrentPage > totalPages)
        {
            ReactionPickerCurrentPage = totalPages;
            return;
        }

        int startIndex = (ReactionPickerCurrentPage - 1) * ReactionPickerPageSize;
        int endExclusive = Math.Min(startIndex + ReactionPickerPageSize, _filteredReactionPickerEmojis.Count);
        for (int i = startIndex; i < endExclusive; i++)
        {
            PagedReactionPickerEmojis.Add(_filteredReactionPickerEmojis[i]);
        }
    }

    /// <summary>
    /// Walks up the visual tree to find the CodeReviewComment or CodeReviewThread DataContext.
    /// </summary>
    private static CodeReviewComment? FindCommentFromDataContext(Control source)
    {
        foreach (Control ancestor in source.GetVisualAncestors().OfType<Control>())
        {
            switch (ancestor.DataContext)
            {
                case CommentNode node:
                    return node.Comment;
                case CodeReviewComment comment:
                    return comment;
                case CodeReviewThread thread:
                    return thread.RootComment;
            }
        }
        return null;
    }

    private static IReadOnlyList<CommentNode> BuildNestedReplies(CodeReviewThread? thread)
    {
        if (thread == null || thread.Replies.Count == 0)
            return [];

        Dictionary<int, CommentNode> byId = new(thread.Replies.Count);
        foreach (CodeReviewComment reply in thread.Replies.OrderBy(r => r.CreatedUtc))
        {
            byId[reply.CommentId] = new CommentNode(reply);
        }

        List<CommentNode> roots = [];
        foreach (CommentNode node in byId.Values)
        {
            int? parentId = node.Comment.ParentCommentId;
            if (parentId.HasValue && parentId.Value != thread.RootComment.CommentId && byId.TryGetValue(parentId.Value, out CommentNode? parent))
            {
                parent.Children.Add(node);
                continue;
            }

            roots.Add(node);
        }

        return roots;
    }

    private void UpdateComposerVisibilityState()
    {
        int? rootCommentId = Thread?.RootComment.CommentId;
        IsRootComposerVisible = rootCommentId.HasValue && ActiveComposerCommentId == rootCommentId.Value;
        IsRootCommentVisible = !(rootCommentId.HasValue && ActiveEditingCommentId == rootCommentId.Value);
        UpdateNodeComposerVisibility(NestedReplies, ActiveComposerCommentId, ActiveEditingCommentId);
    }

    private static void UpdateNodeComposerVisibility(IReadOnlyList<CommentNode> nodes, int? activeCommentId, int? activeEditingCommentId)
    {
        foreach (CommentNode node in nodes)
        {
            node.IsComposerVisible = activeCommentId.HasValue && node.Comment.CommentId == activeCommentId.Value;
            node.IsCommentVisible = !(activeEditingCommentId.HasValue && node.Comment.CommentId == activeEditingCommentId.Value);
            if (node.Children.Count > 0)
            {
                UpdateNodeComposerVisibility(node.Children, activeCommentId, activeEditingCommentId);
            }
        }
    }
}

/// <summary>
/// Event args for reaction badge/picker events on comment threads.
/// </summary>
public sealed class ReactionEventArgs : EventArgs
{
    public CodeReviewComment Comment { get; }
    public string Emoji { get; }
    public bool HasCurrentUserReaction { get; }

    public ReactionEventArgs(CodeReviewComment comment, string emoji, bool hasCurrentUserReaction)
    {
        Comment = comment;
        Emoji = emoji;
        HasCurrentUserReaction = hasCurrentUserReaction;
    }
}

/// <summary>
/// Event args for comment-level actions on comment threads.
/// </summary>
public sealed class CommentEventArgs : EventArgs
{
    public CommentEventArgs(CodeReviewComment comment)
    {
        Comment = comment;
    }

    public CodeReviewComment Comment { get; }
}

/// <summary>
/// UI tree node for rendering nested comment replies.
/// </summary>
public sealed class CommentNode : ReactiveObject
{
    public CommentNode(CodeReviewComment comment)
    {
        Comment = comment;
    }

    public CodeReviewComment Comment { get; }
    public List<CommentNode> Children { get; } = [];

    private bool _isComposerVisible;
    private bool _isCommentVisible = true;

    public bool IsComposerVisible
    {
        get => _isComposerVisible;
        // Custom controls do not use ReactiveUI.SourceGenerators; this state should move to a ViewModel.
        set => this.RaiseAndSetIfChanged(ref _isComposerVisible, value);
    }

    public bool IsCommentVisible
    {
        get => _isCommentVisible;
        // Custom controls do not use ReactiveUI.SourceGenerators; this state should move to a ViewModel.
        set => this.RaiseAndSetIfChanged(ref _isCommentVisible, value);
    }
}
