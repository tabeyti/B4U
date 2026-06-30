using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using B4U.Common;
using B4U.Controls;
using B4U.Models.CodeReview;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.CodeReview;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Collections.Generic;

namespace B4U.Views.Tools;

public partial class DiffDocumentView : ReactiveUserControl<DiffDocumentViewModel>
{
    private readonly DiffLineNumberMargin _diffLineNumberMargin = new();
    private readonly CommentGutterMargin _commentGutterMargin = new();
    private readonly ActiveCommentLineBackgroundRenderer _activeCommentLineBackgroundRenderer = new();
    private DiffMinimapAdapter? _minimapAdapter;
    private bool _isResizingCommentPanel;
    private double _resizeStartY;
    private double _resizeStartHeight;

    public DiffDocumentView()
    {
        InitializeComponent();

        // Temporary code-behind toolbar commands; tracked under the code-behind remediation audit.
        DiffToolbar.PreviousCommand = ReactiveCommand.Create(() => Jump(-1));
        DiffToolbar.NextCommand = ReactiveCommand.Create(() => Jump(+1));

        if (Design.IsDesignMode)
        {
            return;
        }

        _commentGutterMargin.LineClicked += OnCommentGutterLineClicked;
        _commentGutterMargin.CommentIndicatorClicked += OnCommentIndicatorClicked;

        this.WhenActivated(d =>
        {
            DiffDocumentViewModel? viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            d(viewModel.UpdateDiffEditorsInteraction.RegisterHandler(DoDiffEditorsUpdate));
            d(viewModel.WhenAnyValue(vm => vm.FileDiff)
                .Subscribe(_ => RenderCurrentDiff(preserveViewport: true)));

            d(viewModel.CommentOverlay.WhenAnyValue(o => o.HasReviewContext)
                .Subscribe(_ => UpdateCommentGutter()));

            d(viewModel.CommentOverlay.WhenAnyValue(o => o.ReviewContext)
                .Subscribe(_ => UpdateCommentGutter()));

            d(viewModel.CommentOverlay.WhenAnyValue(o => o.ActiveLineAnchor)
                .Subscribe(anchor =>
                {
                    _commentGutterMargin.SetActiveLine(anchor);
                    _diffLineNumberMargin.SetActiveLine(anchor);
                    _activeCommentLineBackgroundRenderer.SetActiveLine(anchor);
                    DiffEditorSurface.Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
                }));

            RenderCurrentDiff(preserveViewport: true);
        });

        _minimapAdapter = new DiffMinimapAdapter(DiffEditorSurface.Editor, DiffMini);
        DiffEditorSurface.TrackResource(_minimapAdapter);

        DiffEditorSurface.Editor.TextArea.TextView.ElementGenerators.Insert(0, new DiffMarkerHiderElementGenerator());
        DiffEditorSurface.Editor.TextArea.TextView.BackgroundRenderers.Add(new DiffLineBackgroundRenderer());
        DiffEditorSurface.Editor.TextArea.TextView.BackgroundRenderers.Add(_activeCommentLineBackgroundRenderer);
        DiffEditorSurface.Editor.TextArea.TextView.ElementGenerators.Add(new DiffHeaderElementGenerator());
        DiffEditorSurface.Editor.TextArea.LeftMargins.Insert(0, _diffLineNumberMargin);
        DiffEditorSurface.Editor.TextArea.LeftMargins.Insert(0, _commentGutterMargin);

        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return;
        }

        if (e.Key == Key.Left)
        {
            Jump(-1);
            e.Handled = true;
        }
        else if (e.Key == Key.Right)
        {
            Jump(+1);
            e.Handled = true;
        }
    }

    private void DoDiffEditorsUpdate(IInteractionContext<int, bool> interaction)
    {
        RenderCurrentDiff(interaction.Input, preserveViewport: false);
        interaction.SetOutput(true);
    }

    private void Jump(int direction)
    {
        TextEditor editor = DiffEditorSurface.Editor;
        if (string.IsNullOrWhiteSpace(editor.Text))
        {
            return;
        }

        var doc = editor.Document;
        if (doc == null || doc.LineCount == 0)
        {
            return;
        }

        int caretLine = Math.Clamp(editor.TextArea.Caret.Line, 1, doc.LineCount);
        List<int> runStarts = new(doc.LineCount);
        char previousMarker = '\0';

        for (int line = 1; line <= doc.LineCount; line++)
        {
            if (!TryGetMarker(line, out char marker))
            {
                previousMarker = '\0';
                continue;
            }

            if (marker != previousMarker)
            {
                runStarts.Add(line);
            }

            previousMarker = marker;
        }

        if (runStarts.Count == 0)
        {
            return;
        }

        int targetLine;
        if (direction > 0)
        {
            targetLine = runStarts[0];
            for (int i = 0; i < runStarts.Count; i++)
            {
                if (runStarts[i] > caretLine)
                {
                    targetLine = runStarts[i];
                    break;
                }
            }
        }
        else
        {
            targetLine = runStarts[runStarts.Count - 1];
            for (int i = runStarts.Count - 1; i >= 0; i--)
            {
                if (runStarts[i] < caretLine)
                {
                    targetLine = runStarts[i];
                    break;
                }
            }
        }

        editor.TextArea.Caret.Position = new TextViewPosition(targetLine, 1);
        editor.ScrollTo(targetLine, 1);
        editor.TextArea.ClearSelection();

        var selectedLine = doc.GetLineByNumber(targetLine);
        editor.Select(selectedLine.Offset, selectedLine.Length);

        bool TryGetMarker(int lineNumber, out char marker)
        {
            marker = '\0';
            if (lineNumber < 1 || lineNumber > doc.LineCount)
            {
                return false;
            }

            var line = doc.GetLineByNumber(lineNumber);
            if (line.Length <= 0)
            {
                return false;
            }

            char c = doc.GetCharAt(line.Offset);
            if (c is '+' or '-')
            {
                marker = c;
                return true;
            }

            return false;
        }
    }

    private async void OnRevertSelectionClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        TextEditor editor = DiffEditorSurface.Editor;
        var doc = editor.Document;
        if (doc is null)
        {
            return;
        }

        var selection = editor.TextArea.Selection;
        int startLine;
        int endLine;

        if (selection == null || selection.IsEmpty)
        {
            startLine = endLine = editor.TextArea.Caret.Line;
        }
        else
        {
            var startPosition = selection.StartPosition;
            var endPosition = selection.EndPosition;
            startLine = Math.Min(startPosition.Line, endPosition.Line);
            endLine = Math.Max(startPosition.Line, endPosition.Line);
        }

        await ViewModel.RunRevertSelectionAsync(startLine, endLine);
    }

    private void RenderCurrentDiff(bool preserveViewport)
    {
        RenderCurrentDiff(targetLine: null, preserveViewport);
    }

    private void RenderCurrentDiff(int targetLine, bool preserveViewport)
    {
        RenderCurrentDiff((int?)targetLine, preserveViewport);
    }

    private void RenderCurrentDiff(int? targetLine, bool preserveViewport)
    {
        if (ViewModel == null)
        {
            return;
        }

        string diffText = ViewModel.FileDiff.IsDiff2
            ? ViewModel.FileDiff.Text
            : ViewModel.FileDiff.TextWithoutFileHeaders;

        DiffEditorSurface.RenderText(diffText, ViewModel.FileDiff.Extension, preserveViewport, targetLine);
        _diffLineNumberMargin.UpdateMapping(diffText);
        _commentGutterMargin.UpdateLineMap(diffText);
        _activeCommentLineBackgroundRenderer.UpdateLineMap(diffText);
        UpdateCommentGutter();
    }

    private void UpdateCommentGutter()
    {
        if (ViewModel?.CommentOverlay == null) return;
        HashSet<CodeReviewLineAnchor> commentedLines = ViewModel.CommentOverlay.GetCommentedLineAnchors();
        _commentGutterMargin.SetReviewActive(ViewModel.CommentOverlay.HasReviewContext);
        _commentGutterMargin.UpdateCommentedLines(commentedLines);
        _minimapAdapter?.UpdateCommentedLines(commentedLines);
    }

    private void OnCommentGutterLineClicked(CodeReviewLineAnchor anchor)
    {
        if (ViewModel?.CommentOverlay == null) return;
        ViewModel.CommentOverlay.OpenComposerAtLine(anchor);
    }

    private void OnCommentIndicatorClicked(CodeReviewLineAnchor anchor)
    {
        if (ViewModel?.CommentOverlay == null) return;
        ViewModel.CommentOverlay.ToggleLineComments(anchor);
    }

    private async void OnCommentThreadReactionToggled(object? sender, ReactionEventArgs e)
    {
        if (ViewModel?.CommentOverlay == null) return;
        await ViewModel.CommentOverlay.ToggleReactionAsync(
            e.Comment,
            e.Emoji,
            e.HasCurrentUserReaction ? true : null);
    }

    private async void OnCommentThreadReactionPicked(object? sender, ReactionEventArgs e)
    {
        if (ViewModel?.CommentOverlay == null) return;
        await ViewModel.CommentOverlay.ToggleReactionAsync(e.Comment, e.Emoji);
    }

    private void OnCommentThreadEditRequested(object? sender, CommentEventArgs e)
    {
        ViewModel?.CommentOverlay.BeginEditComment(e.Comment);
    }

    private void OnCommentPanelResizeHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not InputElement inputElement || ViewModel?.CommentOverlay == null)
        {
            return;
        }

        _isResizingCommentPanel = true;
        _resizeStartY = e.GetPosition(this).Y;
        _resizeStartHeight = ViewModel.CommentOverlay.PanelHeight;
        e.Pointer.Capture(inputElement);
        e.Handled = true;
    }

    private void OnCommentPanelResizeHandleMoved(object? sender, PointerEventArgs e)
    {
        if (!_isResizingCommentPanel || ViewModel?.CommentOverlay == null)
        {
            return;
        }

        double currentY = e.GetPosition(this).Y;
        double deltaY = _resizeStartY - currentY;
        double targetHeight = _resizeStartHeight + deltaY;
        ViewModel.CommentOverlay.PanelHeight = Math.Clamp(
            targetHeight,
            DiffCommentOverlayViewModel.MinPanelHeight,
            DiffCommentOverlayViewModel.MaxPanelHeight);
        e.Handled = true;
    }

    private void OnCommentPanelResizeHandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is InputElement inputElement)
        {
            e.Pointer.Capture(null);
        }

        _isResizingCommentPanel = false;
        e.Handled = true;
    }
}
