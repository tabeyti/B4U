using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using B4U.Models.TimeLapse;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace B4U.Common;

/// <summary>
/// AvaloniaEdit margin that renders time-lapse changelist and user metadata.
/// </summary>
public sealed class TimeLapseAnnotationMargin : LineNumberMargin
{
    private const double ChangeOnlyWidth = 96;
    private const double UserWidth = 168;
    private const double PaddingX = 8;
    private IReadOnlyList<TimeLapseLine> _lines = [];
    private Func<int, string>? _tooltipProvider;
    private string _selectedChange = string.Empty;
    private bool _showUserInfo = true;

    public event EventHandler<int>? LineSelected;

    public TimeLapseAnnotationMargin()
    {
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    public void UpdateLines(
        IReadOnlyList<TimeLapseLine> lines,
        string? selectedChange,
        bool showUserInfo,
        Func<int, string> tooltipProvider)
    {
        _lines = lines;
        _selectedChange = selectedChange ?? string.Empty;
        _showUserInfo = showUserInfo;
        _tooltipProvider = tooltipProvider;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => new(_showUserInfo ? UserWidth : ChangeOnlyWidth, 0);

    public override void Render(DrawingContext ctx)
    {
        TextView? textView = TextView;
        if (textView?.VisualLinesValid != true || Document is null)
        {
            return;
        }

        FontFamily fontFamily = GetValue(TextBlock.FontFamilyProperty) ?? FontFamily.Default;
        FontStyle fontStyle = GetValue(TextBlock.FontStyleProperty);
        FontWeight fontWeight = GetValue(TextBlock.FontWeightProperty);
        Typeface typeface = new(fontFamily, fontStyle, fontWeight);
        double fontSize = TextElement.GetFontSize(this);

        IBrush foreground = ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSecondary, Brushes.Gray);
        IBrush subtleForeground = ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSubtle, Brushes.DarkGray);
        IBrush selectedBrush = ThemeResourceResolver.ResolveBrushWithOpacity(AppBrushKeys.WarningSubtle, 0.30, Brushes.Transparent);
        IBrush borderBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.BorderSubtle, Brushes.Transparent);
        IBrush surfaceBrush = ThemeResourceResolver.ResolveBrushWithOpacity(AppBrushKeys.SurfaceSecondary, 0.65, Brushes.Transparent);

        ctx.FillRectangle(surfaceBrush, new Rect(0, 0, Bounds.Width, Bounds.Height));
        ctx.DrawLine(new Pen(borderBrush, 1), new Point(Bounds.Width - 0.5, 0), new Point(Bounds.Width - 0.5, Bounds.Height));

        string? previousChange = null;
        foreach (VisualLine visualLine in textView.VisualLines)
        {
            int lineNumber = visualLine.FirstDocumentLine.LineNumber;
            if (lineNumber < 1 || lineNumber > _lines.Count)
            {
                continue;
            }

            TimeLapseLine line = _lines[lineNumber - 1];
            double y = visualLine.GetTextLineVisualYPosition(visualLine.TextLines[0], VisualYPosition.TextTop) - textView.VerticalOffset;
            double h = Math.Max(visualLine.Height, textView.DefaultLineHeight);

            if (!string.IsNullOrWhiteSpace(_selectedChange)
                && string.Equals(line.Change, _selectedChange, StringComparison.Ordinal))
            {
                ctx.FillRectangle(selectedBrush, new Rect(0, y, Bounds.Width, h));
            }

            ctx.FillRectangle(new SolidColorBrush(ColorForChange(line.Change)), new Rect(2, y + 1, 4, Math.Max(1, h - 2)));

            bool startsGroup = !string.Equals(line.Change, previousChange, StringComparison.Ordinal);
            string label = BuildLabel(line, startsGroup);
            DrawText(ctx, label, startsGroup ? foreground : subtleForeground, PaddingX, y, typeface, fontSize, Bounds.Width - PaddingX);
            previousChange = line.Change;
        }
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        int lineNumber = GetLineFromPointer(e);
        if (lineNumber < 1 || lineNumber > _lines.Count)
        {
            return;
        }

        LineSelected?.Invoke(this, lineNumber);
        e.Handled = true;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        int lineNumber = GetLineFromPointer(e);
        ToolTip.SetTip(this, lineNumber > 0 ? _tooltipProvider?.Invoke(lineNumber) : null);
    }

    private int GetLineFromPointer(PointerEventArgs e)
    {
        if (TextView is null)
        {
            return 0;
        }

        double visualTop = e.GetPosition(this).Y + TextView.VerticalOffset;
        return TextView.GetDocumentLineByVisualTop(visualTop)?.LineNumber ?? 0;
    }

    private string BuildLabel(TimeLapseLine line, bool startsGroup)
    {
        if (!_showUserInfo || string.IsNullOrWhiteSpace(line.User))
        {
            return line.Change;
        }

        return startsGroup
            ? string.Create(CultureInfo.InvariantCulture, $"{line.Change}  {line.User}")
            : line.Change;
    }

    private static void DrawText(
        DrawingContext ctx,
        string text,
        IBrush foreground,
        double x,
        double y,
        Typeface typeface,
        double fontSize,
        double clipRight)
    {
        double clipWidth = clipRight - x;
        if (clipWidth <= 0)
        {
            return;
        }

        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            foreground);

        using (ctx.PushClip(new Rect(x, y, clipWidth, formatted.Height)))
        {
            ctx.DrawText(formatted, new Point(x, y));
        }
    }

    private static Color ColorForChange(string change)
    {
        int seed = 0;
        foreach (char c in change)
        {
            seed = unchecked((seed * 31) + c);
        }

        byte r = (byte)(80 + Math.Abs(seed % 90));
        byte g = (byte)(100 + Math.Abs((seed / 7) % 90));
        byte b = (byte)(100 + Math.Abs((seed / 17) % 90));
        return Color.FromArgb(190, r, g, b);
    }
}
