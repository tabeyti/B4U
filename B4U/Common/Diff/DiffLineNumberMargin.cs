using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.Utils;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace B4U.Common;

/// <summary>
/// Margin showing two columns of line numbers, one for each side of diff.
/// </summary>
public class DiffLineNumberMargin : LineNumberMargin
{
    const double Gap = 8; // spacing between left and right number columns (in px)
    const double SidePadding = 6; // symmetric padding on both sides

    private List<LineNumberMap> _lineMaps = [];

    public DiffLineNumberMargin()
    {
    }

    public void UpdateMapping(string doc)
    {
        _lineMaps = MapDocumentLines(doc.Split("\n").Select(l => l.Trim()).ToArray());
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Typeface = this.CreateTypeface();
        EmSize = GetValue(TextBlock.FontSizeProperty);

        // How many digits do we need at most?
        int maxDigits = LineCountDigits(Document?.LineCount ?? 0);
        // Keep a minimum of 4 digits
        if (maxDigits < 4) { maxDigits = 4; }

        // Measure width of one digit with current font settings
        var ft = TextFormatterFactory.CreateFormattedText(
            this,
            "0",
            Typeface,
            EmSize,
            Brushes.Black);

        double charWidth = ft.Width;

        // total width:  left column + gap + right column + side paddings
        double totalWidth = maxDigits * charWidth * 2 + Gap + SidePadding * 2;

        return new Size(totalWidth, 0);
    }
    public override void Render(DrawingContext ctx)
    {
        IBrush separatorBrush = ThemeResourceResolver.ResolveBrush("AppBrush.Border.Subtle", Brushes.Transparent);

        var tv = TextView;
        var doc = Document;
        if (tv?.VisualLinesValid != true || doc is null)
            return;

        var foreground = GetValue(TextBlock.ForegroundProperty) ?? Brushes.Black;
        double centerX = Bounds.Width / 2.0;
        double halfGap = Gap / 2.0;

        foreach (var vLine in tv.VisualLines)
        {
            var dLine = vLine.FirstDocumentLine;
            int idx = dLine.LineNumber - 1;

            if (idx < 0 || idx >= _lineMaps.Count)
                continue;

            var map = _lineMaps[idx];

            string leftText = map.OldLine?.ToString() ?? string.Empty;
            string rightText = map.NewLine?.ToString() ?? string.Empty;

            var ftLeft = TextFormatterFactory.CreateFormattedText(this, leftText, Typeface, TextElement.GetFontSize(this), foreground);
            var ftRight = TextFormatterFactory.CreateFormattedText(this, rightText, Typeface, TextElement.GetFontSize(this), foreground);

            double y = vLine.GetTextLineVisualYPosition(
                vLine.TextLines[0], VisualYPosition.TextTop) - tv.VerticalOffset;

            // Center both columns around the middle, separated by Gap
            double xLeft = centerX - halfGap - ftLeft.Width; // right-align left numbers to the left of center
            double xRight = centerX + halfGap;               // left-align right numbers to the right of center

            if (map.IsHeader)
            {
                double middleY = y + vLine.Height / 2;
                var pen = new Pen(separatorBrush, 1);
                ctx.DrawLine(pen, new Point(SidePadding , middleY), new Point(Bounds.Width - SidePadding, middleY));
                continue;
            }


            ctx.DrawText(ftLeft, new Point(xLeft, y));
            ctx.DrawText(ftRight, new Point(xRight, y));
        }
    }

    record LineNumberMap(int? OldLine, int? NewLine, bool IsHeader);

    List<LineNumberMap> MapDocumentLines(string[] lines)
    {
        var maps = new List<LineNumberMap>(lines.Length);
        int? oldNo = null, newNo = null;
        bool inChunk = false;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.StartsWith("@@"))
            {
                // parse @@ -a,b +c,d @@ header
                try
                {
                    var parts = line.Split(new[] { ' ', ',', '+', '-' }, StringSplitOptions.RemoveEmptyEntries);
                    oldNo = int.Parse(parts[1]);
                    newNo = int.Parse(parts[3]);
                    inChunk = true;
                }
                catch
                {
                    oldNo = null;
                    newNo = null;
                    inChunk = false;
                }
                maps.Add(new LineNumberMap(null, null, true));
                continue;
            }

            // Lines before any chunk header (file headers like ---/+++) are treated as headers
            if (!inChunk || oldNo is null || newNo is null)
            {
                maps.Add(new LineNumberMap(null, null, false));
                continue;
            }

            // Inside a chunk - check first character for diff markers
            if (line.Length == 0)
            {
                // Empty line inside chunk treated as context
                maps.Add(new LineNumberMap(oldNo, newNo, false));
                oldNo++; newNo++;
            }
            else if (line[0] == '+')
            {
                maps.Add(new LineNumberMap(null, newNo, false));
                newNo++;
            }
            else if (line[0] == '-')
            {
                maps.Add(new LineNumberMap(oldNo, null, false));
                oldNo++;
            }
            else if (line[0] == '\\') // e.g., "\\ No newline at end of file"
            {
                maps.Add(new LineNumberMap(null, null, false));
            }
            else
            {
                // Context line (space or other)
                maps.Add(new LineNumberMap(oldNo, newNo, false));
                oldNo++; newNo++;
            }
        }
        return maps;
    }

    static int LineCountDigits(int n) => (int)Math.Log10(Math.Max(1, n)) + 1;
}

/// <summary>
/// Creates TextFormatter instances that with the correct TextFormattingMode, if running on .NET 4.0.
/// </summary>
static class TextFormatterFactory
{
    /// <summary>
    /// Creates a <see cref="TextFormatter"/> using the formatting mode used by the specified owner object.
    /// </summary>
    public static TextFormatter Create(Control owner)
    {
        return TextFormatter.Current;
    }

    /// <summary>
    /// Creates formatted text.
    /// </summary>
    /// <param name="element">The owner element. The text formatter setting are read from this element.</param>
    /// <param name="text">The text.</param>
    /// <param name="typeface">The typeface to use. If this parameter is null, the typeface of the <paramref name="element"/> will be used.</param>
    /// <param name="emSize">The font size. If this parameter is null, the font size of the <paramref name="element"/> will be used.</param>
    /// <param name="foreground">The foreground color. If this parameter is null, the foreground of the <paramref name="element"/> will be used.</param>
    /// <returns>A FormattedText object using the specified settings.</returns>
    public static FormattedText CreateFormattedText(Control element, string text, Typeface typeface, double? emSize, IBrush foreground)
    {
        if (element == null)
            throw new ArgumentNullException(nameof(element));
        if (text == null)
            throw new ArgumentNullException(nameof(text));
        if (typeface == default)
            typeface = element.CreateTypeface();
        if (emSize == null)
            emSize = TextElement.GetFontSize(element);
        if (foreground == null)
            foreground = TextElement.GetForeground(element) ?? Brushes.Black;

        return new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            emSize.Value,
            foreground);
    }
}

record LineNumberMap(int? OldLine, int? NewLine, bool IsHeader);
