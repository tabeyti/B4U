using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using B4U.Models.TimeLapse;
using System;
using System.Collections.Generic;

namespace B4U.Common;

/// <summary>
/// Renders time-lapse age and selected-change backgrounds in the shared code editor.
/// </summary>
public sealed class TimeLapseLineBackgroundRenderer : IBackgroundRenderer
{
    private static readonly IBrush SelectedChangeFallback = new SolidColorBrush(Color.FromArgb(42, 255, 183, 77));
    private IReadOnlyList<TimeLapseLine> _lines = [];
    private string _selectedChange = string.Empty;
    private bool _showAging = true;

    public KnownLayer Layer => KnownLayer.Background;

    public void Update(IReadOnlyList<TimeLapseLine> lines, string? selectedChange, bool showAging)
    {
        _lines = lines;
        _selectedChange = selectedChange ?? string.Empty;
        _showAging = showAging;
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (textView.VisualLines.Count == 0)
        {
            return;
        }

        IBrush selectedBrush = ThemeResourceResolver.ResolveBrushWithOpacity(
            AppBrushKeys.WarningSubtle,
            0.28,
            SelectedChangeFallback,
            ThemeResourceResolver.ResolveThemeVariant(textView));

        textView.EnsureVisualLines();
        HashSet<int> processedDocLines = new();

        foreach (VisualLine visualLine in textView.VisualLines)
        {
            DocumentLine docLine = visualLine.FirstDocumentLine;
            int lineNumber = docLine.LineNumber;
            if (!processedDocLines.Add(lineNumber) || lineNumber < 1 || lineNumber > _lines.Count)
            {
                continue;
            }

            TimeLapseLine line = _lines[lineNumber - 1];
            var segment = new SimpleSegment(docLine.Offset, docLine.Length);
            foreach (Rect rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                if (_showAging)
                {
                    drawingContext.FillRectangle(CreateAgeBrush(line.AgeRatio), new Rect(0, rect.Y, textView.Bounds.Width, rect.Height));
                }

                if (!string.IsNullOrWhiteSpace(_selectedChange)
                    && string.Equals(line.Change, _selectedChange, StringComparison.Ordinal))
                {
                    drawingContext.FillRectangle(selectedBrush, new Rect(0, rect.Y, textView.Bounds.Width, rect.Height));
                }
            }
        }
    }

    private static IBrush CreateAgeBrush(double ageRatio)
    {
        double clamped = Math.Clamp(ageRatio, 0d, 1d);
        byte alpha = (byte)(16 + (1d - clamped) * 28);
        byte green = (byte)(150 + clamped * 45);
        byte blue = (byte)(130 + clamped * 60);
        return new SolidColorBrush(Color.FromArgb(alpha, 68, green, blue));
    }
}
