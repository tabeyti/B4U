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
/// Virtualized renderer for Time-lapse annotated file content.
/// </summary>
public sealed class TimeLapseTextViewControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<TimeLapseLine>> LinesProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, IReadOnlyList<TimeLapseLine>>(nameof(Lines), []);

    public static readonly StyledProperty<TimeLapseLine?> SelectedLineProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, TimeLapseLine?>(
            nameof(SelectedLine),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string> SelectedChangeProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, string>(nameof(SelectedChange), string.Empty);

    public static readonly StyledProperty<bool> ShowUserInfoProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, bool>(nameof(ShowUserInfo), true);

    public static readonly StyledProperty<bool> ShowAgingProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, bool>(nameof(ShowAging), true);

    public static readonly StyledProperty<IBrush> BackgroundBrushProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, IBrush>(
            nameof(BackgroundBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceBase, Brushes.Black));

    public static readonly StyledProperty<IBrush> TextBrushProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, IBrush>(
            nameof(TextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextPrimary, Brushes.White));

    public static readonly StyledProperty<IBrush> MutedTextBrushProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, IBrush>(
            nameof(MutedTextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSecondary, Brushes.Gray));

    public static readonly StyledProperty<IBrush> SelectedLineBrushProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, IBrush>(
            nameof(SelectedLineBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentSubtle, Brushes.SlateBlue));

    public static readonly StyledProperty<IBrush> AgingOldBrushProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, IBrush>(
            nameof(AgingOldBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.InfoSubtle, Brushes.DarkSlateBlue));

    public static readonly StyledProperty<IBrush> AgingNewBrushProperty =
        AvaloniaProperty.Register<TimeLapseTextViewControl, IBrush>(
            nameof(AgingNewBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.SuccessSubtle, Brushes.DarkGreen));

    private const double HeaderHeight = 24d;
    private const double RowHeight = 22d;
    private const double LineNumberWidth = 64d;
    private const double ChangeWidth = 92d;
    private const double UserWidth = 120d;
    private const double TextInset = 8d;

    private double _verticalOffset;

    public IReadOnlyList<TimeLapseLine> Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public TimeLapseLine? SelectedLine
    {
        get => GetValue(SelectedLineProperty);
        set => SetValue(SelectedLineProperty, value);
    }

    public string SelectedChange
    {
        get => GetValue(SelectedChangeProperty);
        set => SetValue(SelectedChangeProperty, value);
    }

    public bool ShowUserInfo
    {
        get => GetValue(ShowUserInfoProperty);
        set => SetValue(ShowUserInfoProperty, value);
    }

    public bool ShowAging
    {
        get => GetValue(ShowAgingProperty);
        set => SetValue(ShowAgingProperty, value);
    }

    public IBrush BackgroundBrush
    {
        get => GetValue(BackgroundBrushProperty);
        set => SetValue(BackgroundBrushProperty, value);
    }

    public IBrush TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush MutedTextBrush
    {
        get => GetValue(MutedTextBrushProperty);
        set => SetValue(MutedTextBrushProperty, value);
    }

    public IBrush SelectedLineBrush
    {
        get => GetValue(SelectedLineBrushProperty);
        set => SetValue(SelectedLineBrushProperty, value);
    }

    public IBrush AgingOldBrush
    {
        get => GetValue(AgingOldBrushProperty);
        set => SetValue(AgingOldBrushProperty, value);
    }

    public IBrush AgingNewBrush
    {
        get => GetValue(AgingNewBrushProperty);
        set => SetValue(AgingNewBrushProperty, value);
    }

    public TimeLapseTextViewControl()
    {
        Focusable = true;
    }

    static TimeLapseTextViewControl()
    {
        AffectsRender<TimeLapseTextViewControl>(
            LinesProperty,
            SelectedLineProperty,
            SelectedChangeProperty,
            ShowUserInfoProperty,
            ShowAgingProperty,
            BackgroundBrushProperty,
            TextBrushProperty,
            MutedTextBrushProperty,
            SelectedLineBrushProperty,
            AgingOldBrushProperty,
            AgingNewBrushProperty);
        LinesProperty.Changed.AddClassHandler<TimeLapseTextViewControl>((control, _) =>
        {
            control._verticalOffset = 0d;
            control.InvalidateVisual();
        });
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ClampOffset();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        _verticalOffset -= e.Delta.Y * RowHeight * 3d;
        ClampOffset();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Point point = e.GetPosition(this);
        if (point.Y < HeaderHeight)
        {
            return;
        }

        int lineIndex = (int)Math.Floor((point.Y - HeaderHeight + _verticalOffset) / RowHeight);
        IReadOnlyList<TimeLapseLine> lines = Lines;
        if (lineIndex >= 0 && lineIndex < lines.Count)
        {
            SelectedLine = lines[lineIndex];
            e.Handled = true;
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        Rect bounds = new(Bounds.Size);
        context.DrawRectangle(BackgroundBrush, null, bounds);
        DrawHeader(context, bounds);

        IReadOnlyList<TimeLapseLine> lines = Lines;
        if (lines.Count == 0)
        {
            DrawText(context, "No annotated content", new Point(16d, HeaderHeight + 18d), MutedTextBrush, 13d, bounds.Width - 32d, FontWeight.SemiBold);
            return;
        }

        int firstIndex = Math.Max(0, (int)Math.Floor(_verticalOffset / RowHeight));
        int visibleCount = Math.Min(lines.Count - firstIndex, (int)Math.Ceiling((bounds.Height - HeaderHeight) / RowHeight) + 2);
        double firstY = HeaderHeight - (_verticalOffset - (firstIndex * RowHeight));

        for (int i = 0; i < visibleCount; i++)
        {
            int index = firstIndex + i;
            TimeLapseLine line = lines[index];
            double y = firstY + (i * RowHeight);
            DrawLine(context, line, index, y, bounds.Width);
        }

        DrawScrollbar(context, bounds, lines.Count);
    }

    private void DrawHeader(DrawingContext context, Rect bounds)
    {
        IBrush headerBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceSubtle, Brushes.DimGray);
        context.DrawRectangle(headerBrush, null, new Rect(0d, 0d, bounds.Width, HeaderHeight));
        DrawText(context, "Line", new Point(TextInset, 5d), MutedTextBrush, 11d, LineNumberWidth - TextInset, FontWeight.SemiBold);
        DrawText(context, "Change", new Point(LineNumberWidth + TextInset, 5d), MutedTextBrush, 11d, ChangeWidth - TextInset, FontWeight.SemiBold);
        if (ShowUserInfo)
        {
            DrawText(context, "User", new Point(LineNumberWidth + ChangeWidth + TextInset, 5d), MutedTextBrush, 11d, UserWidth - TextInset, FontWeight.SemiBold);
        }

        double textX = GetTextColumnX();
        DrawText(context, "Content", new Point(textX + TextInset, 5d), MutedTextBrush, 11d, Math.Max(20d, bounds.Width - textX - TextInset), FontWeight.SemiBold);
    }

    private void DrawLine(DrawingContext context, TimeLapseLine line, int index, double y, double width)
    {
        bool isSelected = ReferenceEquals(line, SelectedLine)
            || (!string.IsNullOrWhiteSpace(SelectedChange) && string.Equals(line.Change, SelectedChange, StringComparison.Ordinal));
        IBrush? rowBrush = null;
        if (isSelected)
        {
            rowBrush = SelectedLineBrush;
        }
        else if (ShowAging)
        {
            rowBrush = CreateAgeBrush(line.AgeRatio);
        }
        else if (index % 2 == 1)
        {
            rowBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceSubtle, Brushes.Transparent);
        }

        if (rowBrush != null)
        {
            context.DrawRectangle(rowBrush, null, new Rect(0d, y, width, RowHeight));
        }

        IBrush lineTextBrush = line.IsDeleted ? MutedTextBrush : TextBrush;
        DrawText(context, line.LineNumber.ToString(CultureInfo.InvariantCulture), new Point(TextInset, y + 4d), MutedTextBrush, 12d, LineNumberWidth - TextInset, FontWeight.Regular);
        DrawText(context, line.Change, new Point(LineNumberWidth + TextInset, y + 4d), MutedTextBrush, 12d, ChangeWidth - TextInset, FontWeight.Regular);
        if (ShowUserInfo)
        {
            DrawText(context, line.User, new Point(LineNumberWidth + ChangeWidth + TextInset, y + 4d), MutedTextBrush, 12d, UserWidth - TextInset, FontWeight.Regular);
        }

        double textX = GetTextColumnX();
        DrawText(context, line.Text, new Point(textX + TextInset, y + 4d), lineTextBrush, 12d, Math.Max(20d, width - textX - (TextInset * 2d)), FontWeight.Regular, FontFamily.Parse("Consolas, Cascadia Mono, Courier New"));
    }

    private void DrawScrollbar(DrawingContext context, Rect bounds, int lineCount)
    {
        double contentHeight = lineCount * RowHeight;
        double viewportHeight = Math.Max(1d, bounds.Height - HeaderHeight);
        if (contentHeight <= viewportHeight)
        {
            return;
        }

        double trackHeight = viewportHeight;
        double thumbHeight = Math.Max(28d, trackHeight * viewportHeight / contentHeight);
        double thumbY = HeaderHeight + ((trackHeight - thumbHeight) * _verticalOffset / Math.Max(1d, contentHeight - viewportHeight));
        var thumb = new Rect(bounds.Width - 7d, thumbY, 5d, thumbHeight);
        context.DrawRectangle(ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSubtle, Brushes.Gray), null, thumb, 2d, 2d);
    }

    private double GetTextColumnX() =>
        ShowUserInfo ? LineNumberWidth + ChangeWidth + UserWidth : LineNumberWidth + ChangeWidth;

    private IBrush CreateAgeBrush(double ratio)
    {
        Color oldColor = GetSolidColor(AgingOldBrush, Color.FromArgb(45, 70, 86, 150));
        Color newColor = GetSolidColor(AgingNewBrush, Color.FromArgb(45, 50, 130, 80));
        byte alpha = 56;
        return new SolidColorBrush(Color.FromArgb(
            alpha,
            Interpolate(oldColor.R, newColor.R, ratio),
            Interpolate(oldColor.G, newColor.G, ratio),
            Interpolate(oldColor.B, newColor.B, ratio)));
    }

    private static Color GetSolidColor(IBrush brush, Color fallback) =>
        brush is ISolidColorBrush solid ? solid.Color : fallback;

    private static byte Interpolate(byte left, byte right, double ratio) =>
        (byte)Math.Clamp(left + ((right - left) * ratio), 0d, 255d);

    private void DrawText(
        DrawingContext context,
        string text,
        Point origin,
        IBrush brush,
        double fontSize,
        double maxWidth,
        FontWeight fontWeight,
        FontFamily? fontFamily = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(fontFamily ?? FontFamily.Default, FontStyle.Normal, fontWeight),
            fontSize,
            brush)
        {
            MaxTextWidth = Math.Max(20d, maxWidth),
            Trimming = TextTrimming.CharacterEllipsis
        };
        context.DrawText(formatted, origin);
    }

    private void ClampOffset()
    {
        double maxOffset = Math.Max(0d, (Lines.Count * RowHeight) - Math.Max(1d, Bounds.Height - HeaderHeight));
        _verticalOffset = Math.Clamp(_verticalOffset, 0d, maxOffset);
    }
}
