using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using B4U.Common;
using B4U.Models.TimeLapse;

namespace B4U.Controls;

/// <summary>
/// Compact selectable rail for Time-lapse revisions.
/// </summary>
public sealed class TimeLapseRevisionRailControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<TimeLapseRevision>> RevisionsProperty =
        AvaloniaProperty.Register<TimeLapseRevisionRailControl, IReadOnlyList<TimeLapseRevision>>(
            nameof(Revisions),
            []);

    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<TimeLapseRevisionRailControl, int>(
            nameof(SelectedIndex),
            -1,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<TimeLapseScale> ScaleProperty =
        AvaloniaProperty.Register<TimeLapseRevisionRailControl, TimeLapseScale>(nameof(Scale), TimeLapseScale.Revisions);

    public static readonly StyledProperty<IBrush> TrackBrushProperty =
        AvaloniaProperty.Register<TimeLapseRevisionRailControl, IBrush>(
            nameof(TrackBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.BorderSubtle, Brushes.DimGray));

    public static readonly StyledProperty<IBrush> FillBrushProperty =
        AvaloniaProperty.Register<TimeLapseRevisionRailControl, IBrush>(
            nameof(FillBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentSubtle, Brushes.SlateBlue));

    public static readonly StyledProperty<IBrush> SelectionBrushProperty =
        AvaloniaProperty.Register<TimeLapseRevisionRailControl, IBrush>(
            nameof(SelectionBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue));

    public static readonly StyledProperty<IBrush> TextBrushProperty =
        AvaloniaProperty.Register<TimeLapseRevisionRailControl, IBrush>(
            nameof(TextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSecondary, Brushes.Gray));

    private bool _isPointerDown;
    private double? _dragPreviewX;

    public IReadOnlyList<TimeLapseRevision> Revisions
    {
        get => GetValue(RevisionsProperty);
        set => SetValue(RevisionsProperty, value);
    }

    public int SelectedIndex
    {
        get => GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public TimeLapseScale Scale
    {
        get => GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    public IBrush TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public IBrush FillBrush
    {
        get => GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    public IBrush SelectionBrush
    {
        get => GetValue(SelectionBrushProperty);
        set => SetValue(SelectionBrushProperty, value);
    }

    public IBrush TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public TimeLapseRevisionRailControl()
    {
        Focusable = true;
    }

    static TimeLapseRevisionRailControl()
    {
        AffectsRender<TimeLapseRevisionRailControl>(
            RevisionsProperty,
            SelectedIndexProperty,
            ScaleProperty,
            TrackBrushProperty,
            FillBrushProperty,
            SelectionBrushProperty,
            TextBrushProperty);
        RevisionsProperty.Changed.AddClassHandler<TimeLapseRevisionRailControl>((control, _) => control.ResetPreview());
        SelectedIndexProperty.Changed.AddClassHandler<TimeLapseRevisionRailControl>((control, _) => control.InvalidateVisual());
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return new Size(availableSize.Width, 54d);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _isPointerDown = true;
        e.Pointer.Capture(this);
        Point position = e.GetPosition(this);
        UpdateDragPreview(position);
        SelectAt(position);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_isPointerDown)
        {
            return;
        }

        Point position = e.GetPosition(this);
        UpdateDragPreview(position);
        SelectAt(position);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_isPointerDown)
        {
            return;
        }

        _isPointerDown = false;
        _dragPreviewX = null;
        e.Pointer.Capture(null);
        InvalidateVisual();
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        Rect bounds = new(Bounds.Size);
        IReadOnlyList<TimeLapseRevision> revisions = Revisions;
        if (revisions.Count == 0 || bounds.Width <= 1d)
        {
            DrawCenteredText(context, "No time-lapse revisions", bounds);
            return;
        }

        double left = 14d;
        double right = Math.Max(left + 1d, bounds.Width - 14d);
        double trackY = 18d;
        double labelY = 31d;
        var trackPen = new Pen(TrackBrush, 9d) { LineCap = PenLineCap.Round };
        var fillPen = new Pen(FillBrush, 9d) { LineCap = PenLineCap.Round };
        context.DrawLine(trackPen, new Point(left, trackY), new Point(right, trackY));

        double selectedX = GetXForIndex(SelectedIndex, revisions.Count, left, right);
        context.DrawLine(fillPen, new Point(left, trackY), new Point(selectedX, trackY));
        DrawRevisionTicks(context, revisions, left, right, trackY);
        DrawSelection(context, selectedX, trackY);
        DrawDragPreview(context, left, right, trackY);
        DrawLabels(context, revisions, left, right, labelY);
    }

    private void DrawRevisionTicks(
        DrawingContext context,
        IReadOnlyList<TimeLapseRevision> revisions,
        double left,
        double right,
        double trackY)
    {
        int tickCount = Math.Min(revisions.Count, Math.Max(2, (int)(Bounds.Width / 74d)));
        var pen = new Pen(TextBrush, 1d);
        HashSet<int> drawn = [];
        for (int i = 0; i < tickCount; i++)
        {
            int index = tickCount == 1 ? 0 : (int)Math.Round(i * (revisions.Count - 1d) / (tickCount - 1d));
            if (!drawn.Add(index))
            {
                continue;
            }

            double x = GetXForIndex(index, revisions.Count, left, right);
            context.DrawLine(pen, new Point(x, trackY + 10d), new Point(x, trackY + 16d));
        }
    }

    private void DrawSelection(DrawingContext context, double x, double trackY)
    {
        context.DrawEllipse(SelectionBrush, null, new Point(x, trackY), 9d, 9d);
        context.DrawEllipse(null, new Pen(ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceBase, Brushes.Black), 2d), new Point(x, trackY), 10d, 10d);
    }

    private void DrawDragPreview(DrawingContext context, double left, double right, double trackY)
    {
        if (!_isPointerDown || _dragPreviewX is not double x)
        {
            return;
        }

        x = Math.Clamp(x, left, right);
        using (context.PushOpacity(0.42d))
        {
            context.DrawEllipse(SelectionBrush, null, new Point(x, trackY), 11d, 11d);
        }

        using (context.PushOpacity(0.7d))
        {
            context.DrawEllipse(
                null,
                new Pen(ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceBase, Brushes.Black), 2d),
                new Point(x, trackY),
                12d,
                12d);
        }
    }

    private void DrawLabels(
        DrawingContext context,
        IReadOnlyList<TimeLapseRevision> revisions,
        double left,
        double right,
        double labelY)
    {
        double availableWidth = Math.Max(1d, right - left);
        double fontSize = 11d;
        double minimumLabelGap = 24d;
        int labelCount = Math.Min(revisions.Count, Math.Max(2, (int)(availableWidth / 92d)));
        HashSet<int> candidates = [];
        for (int i = 0; i < labelCount; i++)
        {
            int index = labelCount == 1 ? 0 : (int)Math.Round(i * (revisions.Count - 1d) / (labelCount - 1d));
            candidates.Add(index);
        }

        int selectedIndex = Math.Clamp(SelectedIndex, 0, revisions.Count - 1);
        candidates.Add(selectedIndex);
        candidates.Add(0);
        candidates.Add(revisions.Count - 1);

        List<LabelPlacement> placements = [];
        List<int> orderedCandidates = [.. candidates];
        orderedCandidates.Sort();
        foreach (int index in orderedCandidates)
        {
            FormattedText text = CreateFormattedText(GetRevisionLabel(revisions[index]), fontSize);
            double textWidth = Math.Min(text.Width, Math.Max(48d, availableWidth));
            double x = CenterLabelX(GetXForIndex(index, revisions.Count, left, right), textWidth, left, right);
            var rect = new Rect(x, labelY, textWidth, text.Height);
            placements.Add(new LabelPlacement(index, text, rect));
        }

        foreach (LabelPlacement placement in SelectVisibleLabels(placements, selectedIndex, minimumLabelGap))
        {
            context.DrawText(placement.Text, placement.Bounds.Position);
        }
    }

    private void DrawCenteredText(DrawingContext context, string text, Rect bounds)
    {
        DrawText(context, text, new Point(Math.Max(0d, bounds.Center.X - 90d), Math.Max(0d, bounds.Center.Y - 7d)), 12d, 220d);
    }

    private void DrawText(DrawingContext context, string text, Point origin, double fontSize, double maxWidth)
    {
        FormattedText formatted = CreateFormattedText(text, fontSize, maxWidth);
        context.DrawText(formatted, origin);
    }

    private FormattedText CreateFormattedText(string text, double fontSize, double maxWidth = double.PositiveInfinity)
    {
        return new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default),
            fontSize,
            TextBrush)
        {
            MaxTextWidth = double.IsPositiveInfinity(maxWidth) ? double.PositiveInfinity : Math.Max(20d, maxWidth),
            Trimming = TextTrimming.CharacterEllipsis
        };
    }

    private string GetRevisionLabel(TimeLapseRevision revision) =>
        Scale == TimeLapseScale.Changelists
            ? revision.Change.ToString(CultureInfo.InvariantCulture)
            : $"#{revision.Revision}";

    private void SelectAt(Point point)
    {
        IReadOnlyList<TimeLapseRevision> revisions = Revisions;
        if (revisions.Count == 0)
        {
            return;
        }

        double left = 14d;
        double right = Math.Max(left + 1d, Bounds.Width - 14d);
        double ratio = Math.Clamp((point.X - left) / Math.Max(1d, right - left), 0d, 1d);
        SelectedIndex = (int)Math.Round(ratio * (revisions.Count - 1d));
        InvalidateVisual();
    }

    private void UpdateDragPreview(Point point)
    {
        double left = 14d;
        double right = Math.Max(left + 1d, Bounds.Width - 14d);
        _dragPreviewX = Math.Clamp(point.X, left, right);
        InvalidateVisual();
    }

    private static double GetXForIndex(int index, int count, double left, double right) =>
        count <= 1 ? left : left + ((right - left) * Math.Clamp(Math.Max(0, index) / (count - 1d), 0d, 1d));

    private static double CenterLabelX(double centerX, double textWidth, double left, double right)
    {
        return Math.Clamp(centerX - (textWidth / 2d), left, Math.Max(left, right - textWidth));
    }

    private static IReadOnlyList<LabelPlacement> SelectVisibleLabels(
        IReadOnlyList<LabelPlacement> placements,
        int selectedIndex,
        double minimumGap)
    {
        List<LabelPlacement> visible = [];
        AddPlacementByIndex(visible, placements, selectedIndex, minimumGap);
        AddPlacementByIndex(visible, placements, 0, minimumGap);
        AddPlacementByIndex(visible, placements, placements[^1].Index, minimumGap);

        foreach (LabelPlacement placement in placements)
        {
            AddPlacement(visible, placement, minimumGap);
        }

        visible.Sort((left, right) => left.Bounds.X.CompareTo(right.Bounds.X));
        return visible;
    }

    private static void AddPlacementByIndex(
        List<LabelPlacement> visible,
        IReadOnlyList<LabelPlacement> placements,
        int index,
        double minimumGap)
    {
        for (int i = 0; i < placements.Count; i++)
        {
            if (placements[i].Index == index)
            {
                AddPlacement(visible, placements[i], minimumGap);
                return;
            }
        }
    }

    private static void AddPlacement(List<LabelPlacement> visible, LabelPlacement placement, double minimumGap)
    {
        if (placement.Bounds.Width <= 0d)
        {
            return;
        }

        for (int i = 0; i < visible.Count; i++)
        {
            if (visible[i].Index == placement.Index)
            {
                return;
            }
        }

        Rect padded = placement.Bounds.Inflate(new Thickness(minimumGap / 2d, 0d));
        for (int i = 0; i < visible.Count; i++)
        {
            if (padded.Intersects(visible[i].Bounds))
            {
                return;
            }
        }

        visible.Add(placement);
    }

    private readonly record struct LabelPlacement(int Index, FormattedText Text, Rect Bounds);

    private void ResetPreview()
    {
        InvalidateVisual();
    }
}
