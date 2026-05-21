using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using B4U.Models.CodeReview;
using System;
using System.Collections.Generic;

namespace B4U.Common;

/// <summary>
/// A narrow margin rendered to the left of the diff line number margin.
/// Shows a speech-bubble icon on lines that have comments and a subtle "+" on hover
/// for any diff line that can receive a comment. Clicking triggers a callback.
/// The active (expanded) comment line is highlighted with a distinct color.
/// Only visible when review context is active.
/// </summary>
public sealed class CommentGutterMargin : AbstractMargin
{
    private const double ActiveMarginWidth = 22;

    private static readonly IBrush HoverBrush = new SolidColorBrush(Color.FromArgb(80, 66, 165, 245));
    private static readonly IBrush HoverPlusBrush = new SolidColorBrush(Color.FromRgb(200, 200, 200));
    private static readonly IBrush CommentBubbleFill = new SolidColorBrush(Color.FromRgb(33, 150, 243));
    private static readonly IBrush ActiveBubbleFill = new SolidColorBrush(Color.FromRgb(255, 183, 77));
    private static readonly IBrush BubbleIconBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255));
    private static readonly IBrush ReviewGutterBg = new SolidColorBrush(Color.FromArgb(18, 66, 165, 245));
    private static readonly IBrush ActiveLineBg = new SolidColorBrush(Color.FromArgb(30, 255, 183, 77));
    private static readonly IPen BubbleOutlinePen = new Pen(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), 0.5);

    /// <summary>
    /// Pre-built speech bubble geometry (normalized to ~16x16 viewbox, drawn as filled path).
    /// A rounded rectangle with a small tail at the bottom-left corner.
    /// </summary>
    private static readonly Geometry BubbleGeometry = Geometry.Parse(
        "M 2,1 C 1,1 0,2 0,3 L 0,10 C 0,11 1,12 2,12 L 3,12 L 3,15 L 6,12 L 14,12 C 15,12 16,11 16,10 L 16,3 C 16,2 15,1 14,1 Z");

    /// <summary>
    /// Small dots geometry inside the bubble (three horizontal dots suggesting conversation).
    /// </summary>
    private static readonly Geometry DotsGeometry = Geometry.Parse(
        "M 4,7 A 1,1 0 1 1 4,6.99 Z M 8,7 A 1,1 0 1 1 8,6.99 Z M 12,7 A 1,1 0 1 1 12,6.99 Z");

    private HashSet<CodeReviewLineAnchor> _commentedLineAnchors = new();
    private List<DiffLineMapper.MappedLine> _lineMap = new();
    private int _hoveredDocLine = -1;
    private bool _isReviewActive;
    private CodeReviewLineAnchor? _activeLineAnchor;

    /// <summary>
    /// Raised when the user clicks a line in the comment gutter.
    /// The anchor identifies the side and source line for the new comment.
    /// </summary>
    public event Action<CodeReviewLineAnchor>? LineClicked;

    /// <summary>
    /// Raised when the user clicks a line that already has comments (to expand them).
    /// The int parameter is the right-side source line number.
    /// </summary>
    public event Action<CodeReviewLineAnchor>? CommentIndicatorClicked;

    public CommentGutterMargin()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
        IsHitTestVisible = true;
    }

    /// <summary>
    /// Sets whether a review context is active. The margin collapses when inactive.
    /// </summary>
    public void SetReviewActive(bool active)
    {
        if (_isReviewActive == active) return;
        _isReviewActive = active;
        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>
    /// Updates the set of side-aware line anchors that have comments.
    /// </summary>
    public void UpdateCommentedLines(HashSet<CodeReviewLineAnchor> commentedLineAnchors)
    {
        _commentedLineAnchors = commentedLineAnchors;
        InvalidateVisual();
    }

    /// <summary>
    /// Sets the currently active (expanded) side-aware line anchor, or null if none.
    /// The gutter highlights this line's bubble to show which comment group is displayed.
    /// </summary>
    public void SetActiveLine(CodeReviewLineAnchor? anchor)
    {
        if (_activeLineAnchor == anchor) return;
        _activeLineAnchor = anchor;
        InvalidateVisual();
    }

    /// <summary>
    /// Updates the document line → source line mapping from the diff text.
    /// </summary>
    public void UpdateLineMap(string diffText)
    {
        _lineMap = DiffLineMapper.BuildMap(diffText);
        InvalidateVisual();
    }

    /// <summary>
    /// Subscribe to VisualLinesChanged so we repaint when lines scroll or content changes.
    /// </summary>
    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (oldTextView != null)
        {
            oldTextView.VisualLinesChanged -= OnVisualLinesChanged;
        }
        base.OnTextViewChanged(oldTextView, newTextView);
        if (newTextView != null)
        {
            newTextView.VisualLinesChanged += OnVisualLinesChanged;
        }
        InvalidateVisual();
    }

    private void OnVisualLinesChanged(object? sender, EventArgs e)
    {
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return new Size(_isReviewActive ? ActiveMarginWidth : 0, 0);
    }

    public override void Render(DrawingContext ctx)
    {
        if (!_isReviewActive) return;

        var tv = TextView;
        if (tv?.VisualLinesValid != true) return;

        // Draw subtle background tint to indicate review mode
        ctx.FillRectangle(ReviewGutterBg, new Rect(0, 0, Bounds.Width, Bounds.Height));

        foreach (var vLine in tv.VisualLines)
        {
            int docLine = vLine.FirstDocumentLine.LineNumber;
            DiffLineMapper.MappedLine? mappedLine = GetMappedLine(docLine);
            if (mappedLine == null || mappedLine.Value.IsHeader) continue;

            // Keep Y/height in the same coordinate space as AvaloniaEdit's visual line box.
            // Mixing TextTop with full VisualLine height causes a zoom-dependent vertical drift.
            double y = vLine.VisualTop - tv.VerticalOffset;
            double lineHeight = vLine.Height;
            double cx = Bounds.Width / 2;
            double cy = y + lineHeight / 2;

            CodeReviewLineAnchor? commentAnchor = GetCommentAnchor(mappedLine.Value);
            bool hasComment = commentAnchor.HasValue;
            bool isActive = IsMappedLineActive(mappedLine.Value, commentAnchor);

            if (hasComment)
            {
                // Highlight the full line background for the active bubble
                if (isActive)
                {
                    ctx.FillRectangle(ActiveLineBg, new Rect(0, y, Bounds.Width, lineHeight));
                }

                // Draw a speech bubble icon via geometry, scaled to fit the line.
                // The geometry is designed for a 16x16 viewbox; scale and translate so it
                // renders centered at (cx, cy) within iconSize pixels.
                double iconSize = Math.Min(lineHeight - 4, 14);
                double scale = iconSize / 16.0;
                double iconX = cx - (iconSize / 2);
                double iconY = cy - (iconSize / 2);

                // Combined matrix: scale the 16x16 geometry then translate to target position
                var transform = Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(iconX, iconY);
                using (ctx.PushTransform(transform))
                {
                    IBrush fill = isActive ? ActiveBubbleFill : CommentBubbleFill;
                    ctx.DrawGeometry(fill, BubbleOutlinePen, BubbleGeometry);
                    ctx.DrawGeometry(BubbleIconBrush, null, DotsGeometry);
                }
            }
            else if (isActive)
            {
                ctx.FillRectangle(ActiveLineBg, new Rect(0, y, Bounds.Width, lineHeight));

                double radius = Math.Min(lineHeight / 2 - 2, 7);
                ctx.DrawEllipse(ActiveBubbleFill, BubbleOutlinePen, new Point(cx, cy), radius, radius);

                var ft = new FormattedText(
                    "+",
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    new Typeface("Segoe UI", FontStyle.Normal, FontWeight.Bold),
                    10,
                    BubbleIconBrush);
                ctx.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
            }
            else if (docLine == _hoveredDocLine)
            {
                // Translucent circle with "+" on hover
                double radius = Math.Min(lineHeight / 2 - 2, 7);
                ctx.DrawEllipse(HoverBrush, null, new Point(cx, cy), radius, radius);

                var ft = new FormattedText(
                    "+",
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    new Typeface("Segoe UI", FontStyle.Normal, FontWeight.Bold),
                    10,
                    HoverPlusBrush);
                ctx.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_isReviewActive) return;

        int docLine = GetDocumentLineFromPoint(e.GetPosition(this));
        if (docLine != _hoveredDocLine)
        {
            _hoveredDocLine = docLine;
            InvalidateVisual();
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hoveredDocLine != -1)
        {
            _hoveredDocLine = -1;
            InvalidateVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!_isReviewActive) return;

        int docLine = GetDocumentLineFromPoint(e.GetPosition(this));
        DiffLineMapper.MappedLine? mappedLine = GetMappedLine(docLine);
        if (mappedLine == null || mappedLine.Value.IsHeader) return;

        CodeReviewLineAnchor? commentAnchor = GetCommentAnchor(mappedLine.Value);
        if (commentAnchor.HasValue)
        {
            CommentIndicatorClicked?.Invoke(commentAnchor.Value);
        }
        else
        {
            CodeReviewLineAnchor? newCommentAnchor = GetNewCommentAnchor(mappedLine.Value);
            if (newCommentAnchor == null) return;
            LineClicked?.Invoke(newCommentAnchor.Value);
        }

        e.Handled = true;
    }

    private int GetDocumentLineFromPoint(Point point)
    {
        var tv = TextView;
        if (tv == null) return -1;

        var vl = tv.GetVisualLineFromVisualTop(point.Y + tv.VerticalOffset);
        return vl?.FirstDocumentLine.LineNumber ?? -1;
    }

    private DiffLineMapper.MappedLine? GetMappedLine(int docLine)
    {
        int idx = docLine - 1;
        if (idx < 0 || idx >= _lineMap.Count) return null;
        return _lineMap[idx];
    }

    private CodeReviewLineAnchor? GetCommentAnchor(DiffLineMapper.MappedLine mapped)
    {
        if (mapped.NewLine.HasValue)
        {
            CodeReviewLineAnchor rightAnchor = new(CodeReviewLineSide.Right, mapped.NewLine.Value);
            if (_commentedLineAnchors.Contains(rightAnchor))
            {
                return rightAnchor;
            }
        }

        if (mapped.OldLine.HasValue)
        {
            CodeReviewLineAnchor leftAnchor = new(CodeReviewLineSide.Left, mapped.OldLine.Value);
            if (_commentedLineAnchors.Contains(leftAnchor))
            {
                return leftAnchor;
            }
        }

        return null;
    }

    private static CodeReviewLineAnchor? GetNewCommentAnchor(DiffLineMapper.MappedLine mapped)
    {
        if (mapped.NewLine.HasValue)
        {
            return new CodeReviewLineAnchor(CodeReviewLineSide.Right, mapped.NewLine.Value);
        }

        if (mapped.OldLine.HasValue)
        {
            return new CodeReviewLineAnchor(CodeReviewLineSide.Left, mapped.OldLine.Value);
        }

        return null;
    }

    private bool IsMappedLineActive(DiffLineMapper.MappedLine mappedLine, CodeReviewLineAnchor? commentAnchor)
    {
        if (!_activeLineAnchor.HasValue || mappedLine.IsHeader)
        {
            return false;
        }

        if (commentAnchor.HasValue)
        {
            return _activeLineAnchor.Value == commentAnchor.Value;
        }

        CodeReviewLineAnchor active = _activeLineAnchor.Value;
        return active.Side switch
        {
            CodeReviewLineSide.Left => mappedLine.OldLine.HasValue && mappedLine.OldLine.Value == active.Line,
            CodeReviewLineSide.Right => mappedLine.NewLine.HasValue && mappedLine.NewLine.Value == active.Line,
            _ => false
        };
    }
}
