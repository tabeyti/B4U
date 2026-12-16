using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using B4U.Models.CodeReview;
using System.Collections.Generic;

namespace B4U.Common;

/// <summary>
/// Renders a subtle full-width overlay on the active comment line in the diff editor.
/// </summary>
public sealed class ActiveCommentLineBackgroundRenderer : IBackgroundRenderer
{
    private static readonly IBrush ActiveOverlayBrush = new SolidColorBrush(Color.FromArgb(20, 255, 183, 77));
    private List<DiffLineMapper.MappedLine> _lineMap = [];
    private CodeReviewLineAnchor? _activeLineAnchor;

    public KnownLayer Layer => KnownLayer.Background;

    public void UpdateLineMap(string diffText)
    {
        _lineMap = DiffLineMapper.BuildMap(diffText);
    }

    public void SetActiveLine(CodeReviewLineAnchor? activeLineAnchor)
    {
        _activeLineAnchor = activeLineAnchor;
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (!_activeLineAnchor.HasValue || textView.VisualLines.Count == 0)
        {
            return;
        }

        textView.EnsureVisualLines();
        HashSet<int> processedDocLines = new();

        foreach (VisualLine visualLine in textView.VisualLines)
        {
            DocumentLine docLine = visualLine.FirstDocumentLine;
            if (!processedDocLines.Add(docLine.LineNumber))
            {
                continue;
            }

            DiffLineMapper.MappedLine? mapped = GetMappedLine(docLine.LineNumber);
            if (!mapped.HasValue || !IsActiveMappedLine(mapped.Value))
            {
                continue;
            }

            var segment = new SimpleSegment(docLine.Offset, docLine.Length);
            foreach (Rect rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                // Extend the highlight through the full visible editor row width.
                drawingContext.FillRectangle(ActiveOverlayBrush, new Rect(0, rect.Y, textView.Bounds.Width, rect.Height));
            }
        }
    }

    private DiffLineMapper.MappedLine? GetMappedLine(int documentLine)
    {
        int idx = documentLine - 1;
        if (idx < 0 || idx >= _lineMap.Count)
        {
            return null;
        }

        return _lineMap[idx];
    }

    private bool IsActiveMappedLine(DiffLineMapper.MappedLine mappedLine)
    {
        if (!_activeLineAnchor.HasValue || mappedLine.IsHeader)
        {
            return false;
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
