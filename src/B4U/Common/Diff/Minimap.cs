// Minimap.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit.Rendering;
using B4U.Models.CodeReview;
using System;
using System.Collections.Generic;

namespace B4U.Common;

public sealed class Minimap : Control
{
    private static readonly IBrush FallbackBackgroundBrush = new SolidColorBrush(Color.Parse("#1e1e1e"));
    private static readonly IBrush FallbackInsertedBrush = new SolidColorBrush(Color.FromArgb(180, 0, 200, 0));
    private static readonly IBrush FallbackDeletedBrush = new SolidColorBrush(Color.FromArgb(180, 200, 0, 0));
    private static readonly IBrush FallbackHeaderBrush = new SolidColorBrush(Color.FromArgb(180, 200, 200, 0));
    private static readonly IBrush FallbackContextBrush = new SolidColorBrush(Color.FromArgb(60, 150, 150, 150));
    private static readonly IBrush FallbackViewportBrush = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
    private static readonly IBrush CommentMarkerBrush = new SolidColorBrush(Color.FromRgb(66, 165, 245));
    private static readonly IPen CommentMarkerPen = new Pen(new SolidColorBrush(Color.FromRgb(33, 150, 243)), 1.5);

    public static readonly StyledProperty<ScrollViewer?> TargetScrollViewerProperty =
        AvaloniaProperty.Register<Minimap, ScrollViewer?>(nameof(TargetScrollViewer));

    public static readonly StyledProperty<IReadOnlyList<MiniLine>?> LinesProperty =
        AvaloniaProperty.Register<Minimap, IReadOnlyList<MiniLine>?>(nameof(Lines));

    public static readonly StyledProperty<double> LinePixelHeightProperty =
        AvaloniaProperty.Register<Minimap, double>(nameof(LinePixelHeight), 1.0);

    // Optional: bind to AvaloniaEdit TextView to compute DSV precisely from editor layout
    public static readonly StyledProperty<TextView?> TextViewProperty =
        AvaloniaProperty.Register<Minimap, TextView?>(nameof(TextView));

    // Toggle between ScrollViewer-based mapping (default) and TextView-based mapping
    public static readonly StyledProperty<bool> UseTextViewLayoutProperty =
        AvaloniaProperty.Register<Minimap, bool>(nameof(UseTextViewLayout), false);

    public static readonly StyledProperty<IReadOnlySet<CodeReviewLineAnchor>?> CommentedLinesProperty =
        AvaloniaProperty.Register<Minimap, IReadOnlySet<CodeReviewLineAnchor>?>(nameof(CommentedLines));

    public ScrollViewer? TargetScrollViewer
    {
        get => GetValue(TargetScrollViewerProperty);
        set => SetValue(TargetScrollViewerProperty, value);
    }

    public IReadOnlyList<MiniLine>? Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public double LinePixelHeight
    {
        get => GetValue(LinePixelHeightProperty);
        set => SetValue(LinePixelHeightProperty, value);
    }

    public TextView? TextView
    {
        get => GetValue(TextViewProperty);
        set => SetValue(TextViewProperty, value);
    }

    public bool UseTextViewLayout
    {
        get => GetValue(UseTextViewLayoutProperty);
        set => SetValue(UseTextViewLayoutProperty, value);
    }

    public IReadOnlySet<CodeReviewLineAnchor>? CommentedLines
    {
        get => GetValue(CommentedLinesProperty);
        set => SetValue(CommentedLinesProperty, value);
    }

    public record MiniLine(int Length, char Marker); // Marker: '+', '-', ' ' (context), or '@' (header)

    private List<IReadOnlyList<CodeReviewLineAnchor>> _commentLineMap = new();
    private bool _dragging;
    // Anchor (in minimap pixels) from the top of the viewport rectangle where the user grabbed
    // When null, we treat interactions as clicks (center on position). When set, we drag anchored.
    private double? _dragAnchorPx;
    // Freeze the minimap window start (in document lines) at drag-begin to avoid jitter while mapping
    private double? _dragStartStartLine;
    // Track TextView subscription for invalidation
    private TextView? _subscribedTextView;

    private readonly record struct LayoutMetrics(
        double StartBaseLine,
        int StartLine,
        int EndLine,
        double DocStartLineForView,
        double DocViewLinesForView,
        bool UsesTextViewMetrics,
        double TextViewLineHeight);

    public Minimap()
    {
        AffectsRender<Minimap>(TargetScrollViewerProperty, LinesProperty, LinePixelHeightProperty, TextViewProperty, UseTextViewLayoutProperty, CommentedLinesProperty);

        // Watch scroll geometry
        this.GetObservable(TargetScrollViewerProperty).Subscribe(sv =>
        {
            if (sv != null)
            {
                sv.PropertyChanged += (_, e) =>
                {
                    if (e.Property == ScrollViewer.OffsetProperty ||
                        e.Property == ScrollViewer.ExtentProperty ||
                        e.Property == ScrollViewer.ViewportProperty)
                    {
                        InvalidateVisual();
                    }
                };
            }
            InvalidateVisual();
        });

        // Watch text view lifecycle/events when using TextView-based layout
        this.GetObservable(TextViewProperty).Subscribe(tv =>
        {
            if (_subscribedTextView != null)
            {
                _subscribedTextView.VisualLinesChanged -= OnTextViewVisualLinesChanged;
                _subscribedTextView.PropertyChanged -= OnTextViewPropertyChanged;
            }
            _subscribedTextView = tv;
            if (_subscribedTextView != null)
            {
                _subscribedTextView.VisualLinesChanged += OnTextViewVisualLinesChanged;
                _subscribedTextView.PropertyChanged += OnTextViewPropertyChanged;
            }
            InvalidateVisual();
        });

        PointerPressed += (s, e) => { CaptureAndJump(e); e.Handled = true; };
        PointerMoved += (s, e) => { if (_dragging) JumpToPointerY(e); };
        PointerReleased += (s, e) => { _dragging = false; _dragAnchorPx = null; _dragStartStartLine = null; e.Pointer.Capture(null); };
        PointerCaptureLost += (s, e) => { _dragging = false; _dragAnchorPx = null; _dragStartStartLine = null; };
        PointerWheelChanged += (s, e) => { OnWheel(e); e.Handled = true; };
    }

    private void OnTextViewVisualLinesChanged(object? sender, EventArgs e) => InvalidateVisual();
    private void OnTextViewPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e) => InvalidateVisual();

    /// <summary>
    /// Sets the mapping from document line index (0-based) to side-aware source line anchors.
    /// Used to map commented source lines to their minimap positions.
    /// </summary>
    public void SetCommentLineMap(List<IReadOnlyList<CodeReviewLineAnchor>> map)
    {
        _commentLineMap = map;
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        var sv = TargetScrollViewer;
        var lines = Lines;
        var b = Bounds;
        IBrush backgroundBrush = ThemeResourceResolver.ResolveBrush("AppBrush.Surface.Primary", FallbackBackgroundBrush);
        IBrush insertedBrush = ThemeResourceResolver.ResolveBrush("AppBrush.Success.Subtle", FallbackInsertedBrush);
        IBrush deletedBrush = ThemeResourceResolver.ResolveBrush("AppBrush.Danger.Subtle", FallbackDeletedBrush);
        IBrush headerBrush = ThemeResourceResolver.ResolveBrush("AppBrush.Warning.Subtle", FallbackHeaderBrush);
        IBrush contextBrush = ThemeResourceResolver.ResolveBrush("AppBrush.Text.Subtle", FallbackContextBrush);
        IBrush viewportBrush = ThemeResourceResolver.ResolveBrushWithOpacity("AppBrush.Warning", 0.5, FallbackViewportBrush);

        // Fill entire area so the minimap is fully interactive.
        ctx.FillRectangle(backgroundBrush, new Rect(0, 0, b.Width, b.Height));

        if (lines is null || lines.Count == 0 || sv is null || b.Width <= 0 || b.Height <= 0)
        {
            return;
        }

        int total = lines.Count;
        double fixedLineHeight = Math.Max(0.1, LinePixelHeight);
        var layout = CreateLayoutMetrics(sv, total, fixedLineHeight, b.Height);

        // Find max length for width normalization within visible range
        int maxLen = 1;
        for (int i = layout.StartLine; i < layout.EndLine; i++)
            if (lines[i].Length > maxLen) maxLen = lines[i].Length;

        // Draw fixed-height lines for visible portion
        for (int i = layout.StartLine; i < layout.EndLine; i++)
        {
            var (len, marker) = lines[i];
            double y = (i - layout.StartLine) * fixedLineHeight; // Fixed positioning
            double h = fixedLineHeight; // Fixed height
            double w = Math.Max(2, (double)len / maxLen * b.Width * 0.8); // Width based on line length

            IBrush brush = marker switch
            {
                '+' => insertedBrush,
                '-' => deletedBrush,
                '@' => headerBrush,
                _ => contextBrush
            };

            var rect = new Rect(0, y, w, h);
            ctx.FillRectangle(brush, rect);
        }

        // Draw comment markers on lines that have review comments
        var commentedLines = CommentedLines;
        if (commentedLines != null && commentedLines.Count > 0)
        {
            for (int i = layout.StartLine; i < layout.EndLine; i++)
            {
                if (i < _commentLineMap.Count && HasCommentOnLine(_commentLineMap[i], commentedLines))
                {
                    double y = (i - layout.StartLine) * fixedLineHeight;
                    double markerY = y + (fixedLineHeight / 2);
                    ctx.DrawLine(CommentMarkerPen, new Point(b.Width * 0.82, markerY), new Point(b.Width, markerY));
                    ctx.FillRectangle(CommentMarkerBrush, new Rect(b.Width - 4, y, 4, Math.Max(fixedLineHeight, 2)));
                }
            }
        }

        // Draw viewport rectangle - align with fixed-line minimap window
        double extent = sv.Extent.Height;
        double viewH  = sv.Viewport.Height;

        if (extent > 0)
        {
            if (viewH >= extent)
            {
                // All content fits - draw subtle border around entire minimap
                // ctx.DrawRectangle(new Pen(new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)), 1),
                //     new Rect(0, 0, b.Width, b.Height));
            }
            else
            {
                var (vy, vh) = ComputeViewportRect(layout, fixedLineHeight, b.Height);
                var rect = new Rect(0, vy, b.Width, vh);
                // ctx.DrawRectangle(new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 1), rect);
                ctx.FillRectangle(viewportBrush, rect);
            }
        }
    }

    private static bool HasCommentOnLine(
        IReadOnlyList<CodeReviewLineAnchor> anchors,
        IReadOnlySet<CodeReviewLineAnchor> commentedLines)
    {
        for (int i = 0; i < anchors.Count; i++)
        {
            if (commentedLines.Contains(anchors[i]))
            {
                return true;
            }
        }

        return false;
    }

    private void CaptureAndJump(PointerPressedEventArgs e)
    {
        if (TargetScrollViewer is null) return;
        _dragging = true;
        e.Pointer.Capture(this);
        // Establish an anchor so dragging is immediate and smooth
        var sv = TargetScrollViewer;
        var b = Bounds;
        var pos = e.GetPosition(this);
        if (b.Height > 0 && sv.Extent.Height > 0)
        {
            var lines = Lines;
            int total = lines?.Count ?? 0;
            if (total <= 0)
            {
                _dragAnchorPx = null;
                _dragStartStartLine = null;
                JumpToPointerY(e);
                return;
            }

            double fixedLineHeight = Math.Max(0.1, LinePixelHeight);
            var layout = CreateLayoutMetrics(sv, total, fixedLineHeight, b.Height);
            var (vy, vh) = ComputeViewportRect(layout, fixedLineHeight, b.Height);

            // If press is inside viewport rect, treat as grab/drag; otherwise it's a click.
            if (pos.Y >= vy && pos.Y <= vy + vh)
            {
                _dragAnchorPx = pos.Y - vy;
                _dragStartStartLine = layout.StartBaseLine;
            }
            else
            {
                _dragAnchorPx = null;
                _dragStartStartLine = null;
            }
        }
        else
        {
            _dragAnchorPx = null;
            _dragStartStartLine = null;
        }
        // Jump immediately on press (users expect immediate response when grabbing the viewport)
        JumpToPointerY(e);
    }

    private void JumpToPointerY(PointerEventArgs e)
    {
        if (TargetScrollViewer is null) return;
        var pos = e.GetPosition(this);
        var h = Bounds.Height;
        if (h <= 0 || TargetScrollViewer.Extent.Height <= 0) return;

        double extent = TargetScrollViewer.Extent.Height;
        double viewH = TargetScrollViewer.Viewport.Height;

        // Recompute the minimap window range (must match Render())
        var lines = Lines;
        int total = lines?.Count ?? 0;
        if (total <= 0)
        {
            return;
        }

        double fixedLineHeight = Math.Max(0.1, LinePixelHeight);
        var layout = CreateLayoutMetrics(TargetScrollViewer, total, fixedLineHeight, h);
        var (_, viewportHeightPx) = ComputeViewportRect(layout, fixedLineHeight, h);

        double desiredTopLine;
        if (_dragAnchorPx is double anchor)
        {
            // Keep drag anchored to where the pointer grabbed the viewport rect.
            double clampedAnchor = Math.Clamp(anchor, 0, Math.Max(0, viewportHeightPx));
            double baseStart = _dragStartStartLine ?? layout.StartBaseLine;
            double vyDesired = pos.Y - clampedAnchor;
            desiredTopLine = baseStart + (vyDesired / fixedLineHeight);
        }
        else
        {
            // Click jump to the pointer's target line and center viewport.
            // Use the fractional minimap window baseline so click mapping matches viewport/render math.
            double clampedY = Math.Clamp(pos.Y, 0, h);
            double targetLine = layout.StartBaseLine + (clampedY / fixedLineHeight);
            desiredTopLine = targetLine - (layout.DocViewLinesForView / 2.0);
        }

        double maxDocStart = Math.Max(0, total - layout.DocViewLinesForView);
        desiredTopLine = Math.Clamp(desiredTopLine, 0, maxDocStart);

        double target;
        if (layout.UsesTextViewMetrics)
        {
            target = MapDocumentStartLineToScrollOffset(desiredTopLine, layout.TextViewLineHeight, total, extent, viewH);
        }
        else
        {
            target = MapDocumentStartLineToScrollOffsetByRatio(desiredTopLine, total, layout.DocViewLinesForView, extent, viewH);
        }

        // Ensure target is within valid scroll bounds
        target = Math.Clamp(target, 0, Math.Max(0, extent - viewH));

        TargetScrollViewer.Offset = new Vector(TargetScrollViewer.Offset.X, target);
        // Resync anchor to the applied position so the viewport box tracks the pointer exactly.
        if (_dragAnchorPx is double)
        {
            var appliedLayout = CreateLayoutMetrics(TargetScrollViewer, total, fixedLineHeight, h);
            var (appliedVy, appliedVh) = ComputeViewportRect(appliedLayout, fixedLineHeight, h);
            _dragAnchorPx = Math.Clamp(pos.Y - appliedVy, 0, Math.Max(0, appliedVh));
        }

        InvalidateVisual();
    }

    private void OnWheel(PointerWheelEventArgs e)
    {
        if (TargetScrollViewer is null) return;
        double extent = TargetScrollViewer.Extent.Height;
        double viewH = TargetScrollViewer.Viewport.Height;
        if (extent <= 0 || viewH <= 0) return;

        // Positive delta.Y typically means scroll up; move content accordingly
        const double factor = 0.25; // scroll by 25% of viewport per wheel notch
        double delta = e.Delta.Y;
        double target = TargetScrollViewer.Offset.Y - delta * viewH * factor;
        target = Math.Clamp(target, 0, Math.Max(0, extent - viewH));
        TargetScrollViewer.Offset = new Vector(TargetScrollViewer.Offset.X, target);
        InvalidateVisual();
    }

    private LayoutMetrics CreateLayoutMetrics(ScrollViewer sv, int total, double fixedLineHeight, double controlHeight)
    {
        int maxVisibleLines = Math.Max(1, (int)(controlHeight / fixedLineHeight));

        if (TryGetTextViewViewportMetrics(sv, total, out var docStartLineForView, out var docViewLinesForView, out var textViewLineHeight))
        {
            double vhPx = Math.Max(6, docViewLinesForView * fixedLineHeight);
            double docScrollable = Math.Max(0, total - docViewLinesForView);
            double miniTrackPx = Math.Max(0, controlHeight - vhPx);
            double scrollRatio = docScrollable > 0 ? docStartLineForView / docScrollable : 0;
            double vyPx = scrollRatio * miniTrackPx;
            double startBase = docStartLineForView - (vyPx / fixedLineHeight);
            startBase = Math.Clamp(startBase, 0, Math.Max(0, total - maxVisibleLines));

            int startLine = (int)startBase;
            int endLine = Math.Min(total, startLine + maxVisibleLines);
            return new LayoutMetrics(startBase, startLine, endLine, docStartLineForView, docViewLinesForView, true, textViewLineHeight);
        }

        double extent = sv.Extent.Height;
        double viewY = sv.Offset.Y;
        double viewH = sv.Viewport.Height;
        double scrollRatioFallback = extent > viewH ? viewY / (extent - viewH) : 0;
        double startLineD = scrollRatioFallback * Math.Max(0, total - maxVisibleLines);
        startLineD = Math.Clamp(startLineD, 0, Math.Max(0, total - maxVisibleLines));
        int fallbackStartLine = (int)startLineD;
        int fallbackEndLine = Math.Min(total, fallbackStartLine + maxVisibleLines);
        double fallbackDocStart = extent > 0 ? (viewY / extent) * total : 0;
        double fallbackDocView = extent > 0 ? (viewH / extent) * total : 0;
        return new LayoutMetrics(startLineD, fallbackStartLine, fallbackEndLine, fallbackDocStart, fallbackDocView, false, 0);
    }

    private bool TryGetTextViewViewportMetrics(
        ScrollViewer sv,
        int total,
        out double docStartLineForView,
        out double docViewLinesForView,
        out double textViewLineHeight)
    {
        docStartLineForView = 0;
        docViewLinesForView = 0;
        textViewLineHeight = 0;

        if (!UseTextViewLayout || TextView is null || total <= 0)
        {
            return false;
        }

        try
        {
            var topLine = TextView.GetDocumentLineByVisualTop(sv.Offset.Y);
            if (topLine is null)
            {
                return false;
            }

            textViewLineHeight = Math.Max(1, TextView.DefaultLineHeight);
            double topLineVisualTop = TextView.GetVisualTopByDocumentLine(topLine.LineNumber);
            double fractionalTop = (sv.Offset.Y - topLineVisualTop) / textViewLineHeight;
            fractionalTop = Math.Clamp(fractionalTop, 0, 1);

            docStartLineForView = (topLine.LineNumber - 1) + fractionalTop;
            docViewLinesForView = Math.Max(1, sv.Viewport.Height / textViewLineHeight);

            double maxStart = Math.Max(0, total - docViewLinesForView);
            docStartLineForView = Math.Clamp(docStartLineForView, 0, maxStart);

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static (double Y, double Height) ComputeViewportRect(LayoutMetrics layout, double fixedLineHeight, double controlHeight)
    {
        double vy = (layout.DocStartLineForView - layout.StartBaseLine) * fixedLineHeight;
        double vh = Math.Max(6, layout.DocViewLinesForView * fixedLineHeight);
        vy = Math.Clamp(vy, 0, Math.Max(0, controlHeight - vh));
        vh = Math.Min(vh, controlHeight);
        return (vy, vh);
    }

    private double MapDocumentStartLineToScrollOffset(double docStartLine, double lineHeight, int total, double extent, double viewH)
    {
        if (TextView is null || lineHeight <= 0)
        {
            double docViewLinesFallback = extent > 0 ? (viewH / extent) * total : 0;
            return MapDocumentStartLineToScrollOffsetByRatio(docStartLine, total, docViewLinesFallback, extent, viewH);
        }

        try
        {
            double clamped = Math.Clamp(docStartLine, 0, Math.Max(0, total - 1));
            int lineIndex = (int)Math.Floor(clamped);
            double fractional = clamped - lineIndex;
            int lineNumber = Math.Clamp(lineIndex + 1, 1, total);

            double lineTop = TextView.GetVisualTopByDocumentLine(lineNumber);
            double target = lineTop + (fractional * lineHeight);
            return Math.Clamp(target, 0, Math.Max(0, extent - viewH));
        }
        catch
        {
            double docViewLinesFallback = extent > 0 ? (viewH / extent) * total : 0;
            return MapDocumentStartLineToScrollOffsetByRatio(docStartLine, total, docViewLinesFallback, extent, viewH);
        }
    }

    private static double MapDocumentStartLineToScrollOffsetByRatio(
        double docStartLine,
        int total,
        double docViewLines,
        double extent,
        double viewH)
    {
        double docScrollable = Math.Max(0, total - docViewLines);
        if (docScrollable <= 0)
        {
            return 0;
        }

        double scrollRange = Math.Max(1, extent - viewH);
        double normalized = Math.Clamp(docStartLine / docScrollable, 0, 1);
        return normalized * scrollRange;
    }
}
