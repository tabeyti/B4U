using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using B4U.Perforce.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace B4U.Common;

/// <summary>
/// AvaloniaEdit margin that renders grouped p4 annotate metadata.
/// </summary>
public sealed class BlameAnnotationMargin : LineNumberMargin
{
    private const double WidthPx = 154;
    private const double PaddingX = 8;
    private IReadOnlyList<BlameLine> _lines = [];
    private Func<int, string>? _tooltipProvider;
    private string? _selectedChange;
    private string? _contextChange;

    public event EventHandler<string>? ChangeClicked;

    public BlameAnnotationMargin()
    {
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        ContextRequested += OnContextRequested;
        Cursor = new Cursor(StandardCursorType.Hand);
        ContextMenu = CreateContextMenu();
    }

    public void UpdateLines(IReadOnlyList<BlameLine> lines, string? selectedChange, Func<int, string> tooltipProvider)
    {
        _lines = lines;
        _selectedChange = selectedChange;
        _tooltipProvider = tooltipProvider;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => new(WidthPx, 0);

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

        IBrush foreground = GetValue(TextBlock.ForegroundProperty) ?? Brushes.Gray;
        IBrush subtleForeground = ThemeResourceResolver.ResolveBrush("AppBrush.Text.Subtle", Brushes.Gray);
        IBrush selectedBrush = ThemeResourceResolver.ResolveBrushWithOpacity("AppBrush.Warning.Subtle", 0.22, new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)));
        IBrush borderBrush = ThemeResourceResolver.ResolveBrush("AppBrush.Border.Subtle", Brushes.Transparent);

        ctx.FillRectangle(ThemeResourceResolver.ResolveBrushWithOpacity("AppBrush.Surface.Secondary", 0.65, Brushes.Transparent), new Rect(0, 0, Bounds.Width, Bounds.Height));
        ctx.DrawLine(new Pen(borderBrush, 1), new Point(Bounds.Width - 0.5, 0), new Point(Bounds.Width - 0.5, Bounds.Height));

        string? previousChange = null;
        foreach (VisualLine visualLine in textView.VisualLines)
        {
            int lineNumber = visualLine.FirstDocumentLine.LineNumber;
            if (lineNumber < 1 || lineNumber > _lines.Count)
            {
                continue;
            }

            BlameLine blameLine = _lines[lineNumber - 1];
            double y = visualLine.GetTextLineVisualYPosition(visualLine.TextLines[0], VisualYPosition.TextTop) - textView.VerticalOffset;
            double h = Math.Max(visualLine.Height, textView.DefaultLineHeight);
            string change = blameLine.Change;

            if (string.Equals(change, _selectedChange, StringComparison.Ordinal))
            {
                ctx.FillRectangle(selectedBrush, new Rect(0, y, Bounds.Width, h));
            }

            Color groupColor = ColorForChange(change);
            ctx.FillRectangle(new SolidColorBrush(groupColor), new Rect(2, y + 1, 4, Math.Max(1, h - 2)));

            bool startsGroup = !string.Equals(change, previousChange, StringComparison.Ordinal);
            if (startsGroup)
            {
                string label = string.IsNullOrWhiteSpace(blameLine.User)
                    ? change
                    : $"{change}  {blameLine.User}";
                DrawText(ctx, label, foreground, PaddingX, y, typeface, fontSize, Bounds.Width - PaddingX);
            }
            else
            {
                DrawText(ctx, change, subtleForeground, PaddingX, y, typeface, fontSize, Bounds.Width - PaddingX);
            }

            previousChange = change;
        }
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        string? change = GetChangeFromPointer(e);
        if (string.IsNullOrWhiteSpace(change))
        {
            return;
        }

        _contextChange = change;
        _selectedChange = change;
        InvalidateVisual();

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ChangeClicked?.Invoke(this, change);
            e.Handled = true;
        }
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        int lineNumber = GetLineFromPointer(e);
        ToolTip.SetTip(this, lineNumber > 0 ? _tooltipProvider?.Invoke(lineNumber) : null);
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        string? change = null;
        if (e.TryGetPosition(this, out Point position))
        {
            change = GetChangeFromPoint(position);
        }

        if (string.IsNullOrWhiteSpace(change))
        {
            e.Handled = true;
            return;
        }

        _contextChange = change;
        _selectedChange = change;
        InvalidateVisual();
    }

    private string? GetChangeFromPointer(PointerEventArgs e)
    {
        int lineNumber = GetLineFromPointer(e);
        return lineNumber >= 1 && lineNumber <= _lines.Count
            ? _lines[lineNumber - 1].Change
            : null;
    }

    private string? GetChangeFromPoint(Point position)
    {
        int lineNumber = GetLineFromPoint(position);
        return lineNumber >= 1 && lineNumber <= _lines.Count
            ? _lines[lineNumber - 1].Change
            : null;
    }

    private int GetLineFromPointer(PointerEventArgs e)
    {
        return GetLineFromPoint(e.GetPosition(this));
    }

    private int GetLineFromPoint(Point position)
    {
        if (TextView is null)
        {
            return 0;
        }

        double visualTop = position.Y + TextView.VerticalOffset;
        return TextView.GetDocumentLineByVisualTop(visualTop)?.LineNumber ?? 0;
    }

    private ContextMenu CreateContextMenu()
    {
        var openItem = new MenuItem { Header = "Open Changelist" };
        openItem.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_contextChange))
            {
                ChangeClicked?.Invoke(this, _contextChange);
            }
        };

        return new ContextMenu
        {
            Items = { openItem }
        };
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
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            foreground);
        double clipWidth = clipRight - x;
        if (clipWidth <= 0)
        {
            return;
        }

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

        byte r = (byte)(90 + Math.Abs(seed % 100));
        byte g = (byte)(90 + Math.Abs((seed / 7) % 100));
        byte b = (byte)(90 + Math.Abs((seed / 17) % 100));
        return Color.FromArgb(180, r, g, b);
    }
}
