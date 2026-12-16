using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Models.CodeReview;

namespace B4U.ViewModels.Tools.CodeReview;

/// <summary>
/// Manages the comment overlay state for a diff document when review context is active.
/// Tracks which lines have comments, the active composer, and handles posting.
/// </summary>
public partial class DiffCommentOverlayViewModel : ReactiveObject
{
    public const double DefaultPanelHeight = 240;
    public const double MinPanelHeight = 140;
    public const double MaxPanelHeight = 520;

    private readonly ILogger _logger;

    [Reactive] private DiffReviewContext? _reviewContext;
    [Reactive] private bool _isComposerOpen;
    [Reactive] private int? _composerLine;
    [Reactive] private CodeReviewLineAnchor? _composerAnchor;
    [Reactive] private string _composerBody = string.Empty;
    [Reactive] private int? _replyToCommentId;
    [Reactive] private int? _editingCommentId;
    [Reactive] private bool _isBusy;
    [Reactive] private bool _hasReviewContext;

    /// <summary>
    /// Whether the comment panel should be visible (expanded group or composer open).
    /// </summary>
    [Reactive] private bool _isPanelOpen;
    [Reactive] private double _panelHeight = DefaultPanelHeight;

    /// <summary>
    /// Lines that have at least one comment thread anchored to them.
    /// </summary>
    public ObservableCollection<DiffLineCommentGroup> LineComments { get; } = new();

    /// <summary>
    /// The currently expanded line comment group (when user clicks a gutter indicator).
    /// </summary>
    [Reactive] private DiffLineCommentGroup? _expandedGroup;

    public DiffCommentOverlayViewModel(ILogger logger)
    {
        _logger = logger;

        this.WhenAnyValue(vm => vm.ReviewContext)
            .Subscribe(_ =>
            {
                HasReviewContext = ReviewContext != null;
                RebuildLineComments();
            });

        this.WhenAnyValue(vm => vm.ExpandedGroup, vm => vm.IsComposerOpen,
                (group, composer) => group != null || composer)
            .Subscribe(open => IsPanelOpen = open);

        this.WhenAnyValue(vm => vm.ComposerAnchor)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(ComposerTargetLabel));
                this.RaisePropertyChanged(nameof(ActiveLineAnchor));
            });

        this.WhenAnyValue(vm => vm.ExpandedGroup)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(IsThreadPanelVisible));
                this.RaisePropertyChanged(nameof(ActiveLineAnchor));
            });
    }

    /// <summary>
    /// Closes the comment panel by clearing expanded group and composer.
    /// </summary>
    [ReactiveCommand]
    private void ClosePanel()
    {
        ExpandedGroup = null;
        CloseComposer();
    }

    /// <summary>
    /// Sets the review context for this diff. Called when the diff shows a review file.
    /// </summary>
    public void SetReviewContext(DiffReviewContext? context)
    {
        ReviewContext = context;
    }

    /// <summary>
    /// Clears review context (e.g. when switching to a non-review diff).
    /// </summary>
    public void ClearReviewContext()
    {
        ReviewContext = null;
        CloseComposer();
        ExpandedGroup = null;
    }

    /// <summary>
    /// Opens the line comment composer for a specific side-aware line anchor.
    /// </summary>
    public void OpenComposerAtLine(CodeReviewLineAnchor anchor)
    {
        if (ReviewContext == null) return;
        ReplyToCommentId = null;
        EditingCommentId = null;
        ComposerAnchor = anchor;
        ComposerLine = anchor.Line;
        ComposerBody = string.Empty;
        IsComposerOpen = true;
        ExpandedGroup = null;
        EnsurePanelHeightInRange();
        RaiseComposerModePropertiesChanged();
    }

    /// <summary>
    /// Opens the line comment composer for a specific right-side line number.
    /// </summary>
    public void OpenComposerAtLine(int rightLine)
    {
        OpenComposerAtLine(new CodeReviewLineAnchor(CodeReviewLineSide.Right, rightLine));
    }

    /// <summary>
    /// Human-readable target for the open composer.
    /// </summary>
    public string ComposerTargetLabel => ComposerAnchor switch
    {
        { Side: CodeReviewLineSide.Left, Line: int line } => $"removed/left line {line}",
        { Side: CodeReviewLineSide.Right, Line: int line } => $"added/right line {line}",
        _ => "line"
    };

    /// <summary>
    /// True when the open composer is for inline replies.
    /// </summary>
    public bool IsInlineReplyComposerOpen => IsComposerOpen && ReplyToCommentId.HasValue;

    /// <summary>
    /// True when the bottom composer should be shown (new line comment or edit).
    /// </summary>
    public bool IsStandaloneComposerOpen => IsComposerOpen && !ReplyToCommentId.HasValue;

    /// <summary>
    /// True when the bottom composer should be shown for a new line comment.
    /// </summary>
    public bool IsBottomComposerOpen => IsComposerOpen && !ReplyToCommentId.HasValue && !EditingCommentId.HasValue;
    public bool IsThreadPanelVisible => ExpandedGroup != null && !IsBottomComposerOpen;
    public CodeReviewLineAnchor? ActiveLineAnchor => ExpandedGroup?.Anchor ?? (IsBottomComposerOpen ? ComposerAnchor : null);

    /// <summary>
    /// Active comment id for inline reply or edit composer rendering.
    /// </summary>
    public int? ActiveInlineComposerCommentId => ReplyToCommentId ?? EditingCommentId;

    /// <summary>
    /// Toggles expansion of comments at a specific side-aware line anchor.
    /// </summary>
    public void ToggleLineComments(CodeReviewLineAnchor anchor)
    {
        DiffLineCommentGroup? group = LineComments.FirstOrDefault(g => g.Anchor == anchor);
        if (group == null) return;

        if (ExpandedGroup?.Anchor == anchor)
        {
            ExpandedGroup = null;
        }
        else
        {
            CloseComposer();
            ExpandedGroup = group;
            EnsurePanelHeightInRange();
        }
    }

    /// <summary>
    /// Toggles expansion of comments at a right-side line number.
    /// </summary>
    public void ToggleLineComments(int rightLine)
    {
        ToggleLineComments(new CodeReviewLineAnchor(CodeReviewLineSide.Right, rightLine));
    }

    [ReactiveCommand]
    private async Task SubmitLineCommentAsync()
    {
        if (string.IsNullOrWhiteSpace(ComposerBody) || IsBusy || ReviewContext == null) return;

        IsBusy = true;
        try
        {
            string body = ComposerBody.Trim();

            if (EditingCommentId.HasValue)
            {
                if (ReviewContext.EditCommentAsync == null)
                {
                    return;
                }

                bool success = await ReviewContext.EditCommentAsync(EditingCommentId.Value, body);
                if (!success)
                {
                    _logger.Warning("Failed to edit comment {CommentId}", EditingCommentId.Value);
                    return;
                }
            }
            else if (ReplyToCommentId.HasValue)
            {
                if (ReviewContext.ReplyToCommentAsync == null)
                {
                    return;
                }

                CodeReviewComment? reply = await ReviewContext.ReplyToCommentAsync(ReplyToCommentId.Value, body);
                if (reply == null)
                {
                    _logger.Warning("Failed to reply to comment {CommentId}", ReplyToCommentId.Value);
                    return;
                }
            }
            else
            {
                if (ComposerAnchor == null || ReviewContext.PostCommentAsync == null)
                {
                    return;
                }

                CodeReviewComment? comment = await ReviewContext.PostCommentAsync(body, ComposerAnchor);
                if (comment == null)
                {
                    _logger.Warning("Failed to post line comment at {Side} line {Line}", ComposerAnchor.Value.Side, ComposerAnchor.Value.Line);
                    return;
                }
            }

            CloseComposer();
            await RefreshContextAsync();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error submitting diff comment mutation");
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
        ComposerAnchor = null;
        ComposerLine = null;
        ReplyToCommentId = null;
        EditingCommentId = null;
        RaiseComposerModePropertiesChanged();
    }

    [ReactiveCommand]
    private void OpenReplyComposer(int commentId)
    {
        ReplyToCommentId = commentId;
        EditingCommentId = null;
        ComposerBody = string.Empty;
        IsComposerOpen = true;
        RaiseComposerModePropertiesChanged();
    }

    public void BeginEditComment(CodeReviewComment comment)
    {
        EditingCommentId = comment.CommentId;
        ReplyToCommentId = null;
        ComposerBody = comment.Body;
        IsComposerOpen = true;
        RaiseComposerModePropertiesChanged();
    }

    public async Task ToggleReactionAsync(CodeReviewComment comment, string emoji, bool? removeExisting = null)
    {
        if (IsBusy || ReviewContext?.ToggleReactionAsync == null || string.IsNullOrWhiteSpace(emoji)) return;

        IsBusy = true;
        try
        {
            await ReviewContext.ToggleReactionAsync(comment, emoji, removeExisting);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error toggling reaction for comment {CommentId}", comment.CommentId);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Returns the set of side-aware line anchors that have comments.
    /// Used by the gutter margin to know which lines to decorate.
    /// </summary>
    public HashSet<CodeReviewLineAnchor> GetCommentedLineAnchors()
    {
        HashSet<CodeReviewLineAnchor> anchors = new();
        if (ReviewContext?.FileThreads == null) return anchors;

        foreach (CodeReviewThread thread in ReviewContext.FileThreads)
        {
            if (thread.LineAnchor is { } anchor)
            {
                anchors.Add(anchor);
            }
        }

        return anchors;
    }

    private void RebuildLineComments()
    {
        CodeReviewLineAnchor? expandedAnchor = ExpandedGroup?.Anchor;
        LineComments.Clear();
        ExpandedGroup = null;

        if (ReviewContext?.FileThreads == null) return;

        IEnumerable<IGrouping<CodeReviewLineAnchor, CodeReviewThread>> grouped = ReviewContext.FileThreads
            .Where(t => t.LineAnchor.HasValue)
            .GroupBy(t => t.LineAnchor!.Value)
            .OrderBy(g => g.Key.Line);

        foreach (var group in grouped)
        {
            LineComments.Add(new DiffLineCommentGroup
            {
                Anchor = group.Key,
                Threads = group.ToList()
            });
        }

        if (expandedAnchor.HasValue)
        {
            ExpandedGroup = LineComments.FirstOrDefault(g => g.Anchor == expandedAnchor.Value);
        }
    }

    private async Task RefreshContextAsync()
    {
        if (ReviewContext?.RefreshAsync != null)
        {
            await ReviewContext.RefreshAsync();
        }
    }

    private void RaiseComposerModePropertiesChanged()
    {
        this.RaisePropertyChanged(nameof(IsInlineReplyComposerOpen));
        this.RaisePropertyChanged(nameof(IsStandaloneComposerOpen));
        this.RaisePropertyChanged(nameof(IsBottomComposerOpen));
        this.RaisePropertyChanged(nameof(IsThreadPanelVisible));
        this.RaisePropertyChanged(nameof(ActiveInlineComposerCommentId));
        this.RaisePropertyChanged(nameof(ActiveLineAnchor));
    }

    public void ResizePanelBy(double deltaHeight)
    {
        PanelHeight = Math.Clamp(PanelHeight + deltaHeight, MinPanelHeight, MaxPanelHeight);
    }

    private void EnsurePanelHeightInRange()
    {
        PanelHeight = Math.Clamp(PanelHeight, MinPanelHeight, MaxPanelHeight);
    }
}

/// <summary>
/// A group of comment threads anchored to a specific right-side line in the diff.
/// </summary>
public sealed class DiffLineCommentGroup
{
    public CodeReviewLineAnchor Anchor { get; init; }
    public int RightLine => Anchor.Line;
    public IReadOnlyList<CodeReviewThread> Threads { get; init; } = [];
    public int TotalCommentCount => Threads.Sum(t => 1 + t.Replies.Count);
}
