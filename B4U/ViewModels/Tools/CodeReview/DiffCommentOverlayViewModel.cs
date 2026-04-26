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
    private readonly ILogger _logger;

    [Reactive] private DiffReviewContext? _reviewContext;
    [Reactive] private bool _isComposerOpen;
    [Reactive] private int? _composerLine;
    [Reactive] private string _composerBody = string.Empty;
    [Reactive] private bool _isBusy;
    [Reactive] private bool _hasReviewContext;

    /// <summary>
    /// Whether the comment panel should be visible (expanded group or composer open).
    /// </summary>
    [Reactive] private bool _isPanelOpen;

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
    /// Opens the line comment composer for a specific right-side line number.
    /// </summary>
    public void OpenComposerAtLine(int rightLine)
    {
        if (ReviewContext == null) return;
        ComposerLine = rightLine;
        ComposerBody = string.Empty;
        IsComposerOpen = true;
        ExpandedGroup = null;
    }

    /// <summary>
    /// Toggles expansion of comments at a specific right-side line number.
    /// </summary>
    public void ToggleLineComments(int rightLine)
    {
        DiffLineCommentGroup? group = LineComments.FirstOrDefault(g => g.RightLine == rightLine);
        if (group == null) return;

        if (ExpandedGroup?.RightLine == rightLine)
        {
            ExpandedGroup = null;
        }
        else
        {
            ExpandedGroup = group;
        }
    }

    [ReactiveCommand]
    private async Task SubmitLineCommentAsync()
    {
        if (string.IsNullOrWhiteSpace(ComposerBody) || ComposerLine == null || IsBusy) return;
        if (ReviewContext?.PostCommentAsync == null) return;

        IsBusy = true;
        try
        {
            CodeReviewComment? comment = await ReviewContext.PostCommentAsync(
                ComposerBody.Trim(), ComposerLine);
            if (comment == null)
            {
                _logger.Warning("Failed to post line comment at line {Line}", ComposerLine);
                return;
            }

            CloseComposer();

            if (ReviewContext.RefreshAsync != null)
            {
                await ReviewContext.RefreshAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error posting line comment at line {Line}", ComposerLine);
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
        ComposerLine = null;
    }

    /// <summary>
    /// Returns the set of right-side line numbers that have comments.
    /// Used by the gutter margin to know which lines to decorate.
    /// </summary>
    public HashSet<int> GetCommentedRightLines()
    {
        HashSet<int> lines = new();
        if (ReviewContext?.FileThreads == null) return lines;

        foreach (CodeReviewThread thread in ReviewContext.FileThreads)
        {
            if (thread.RightLine.HasValue)
            {
                lines.Add(thread.RightLine.Value);
            }
        }

        return lines;
    }

    private void RebuildLineComments()
    {
        LineComments.Clear();
        ExpandedGroup = null;

        if (ReviewContext?.FileThreads == null) return;

        var grouped = ReviewContext.FileThreads
            .Where(t => t.RightLine.HasValue)
            .GroupBy(t => t.RightLine!.Value)
            .OrderBy(g => g.Key);

        foreach (var group in grouped)
        {
            LineComments.Add(new DiffLineCommentGroup
            {
                RightLine = group.Key,
                Threads = group.ToList()
            });
        }
    }
}

/// <summary>
/// A group of comment threads anchored to a specific right-side line in the diff.
/// </summary>
public sealed class DiffLineCommentGroup
{
    public int RightLine { get; init; }
    public IReadOnlyList<CodeReviewThread> Threads { get; init; } = [];
    public int TotalCommentCount => Threads.Sum(t => 1 + t.Replies.Count);
}
