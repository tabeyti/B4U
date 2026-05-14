using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using B4U.Models.CodeReview;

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

    /// <summary>
    /// Emoji picker entries loaded from the same emoji-datasource registry Swarm uses.
    /// </summary>
    public ObservableCollection<ReactionPickerEmoji> ReactionPickerEmojis { get; } = new();

    public CommentThreadControl()
    {
        InitializeComponent();
        foreach (ReactionPickerEmoji emoji in ReactionEmojis.FallbackPickerEmojis)
        {
            ReactionPickerEmojis.Add(emoji);
        }
        _ = LoadReactionPickerEmojisAsync();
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

    private async Task LoadReactionPickerEmojisAsync()
    {
        IReadOnlyList<ReactionPickerEmoji> emojis = await ReactionEmojiRegistry.GetPickerEmojisAsync().ConfigureAwait(true);
        ReactionPickerEmojis.Clear();
        foreach (ReactionPickerEmoji emoji in emojis)
        {
            ReactionPickerEmojis.Add(emoji);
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
public sealed class CommentNode
{
    public CommentNode(CodeReviewComment comment)
    {
        Comment = comment;
    }

    public CodeReviewComment Comment { get; }
    public List<CommentNode> Children { get; } = [];
}
