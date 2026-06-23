using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using System.Collections.Generic;

namespace B4U.Common;

/// <summary>
/// Background renderer that fills the entire visual row for diff lines
/// (those starting with '+' or '-').
/// </summary>
public sealed class DiffLineBackgroundRenderer : IBackgroundRenderer
{
    private static readonly IBrush FallbackInsertedBrushDark = new SolidColorBrush(Color.Parse("#1C5A25"));
    private static readonly IBrush FallbackDeletedBrushDark  = new SolidColorBrush(Color.Parse("#7A1F24"));
    private static readonly IBrush FallbackInsertedBrushLight = new SolidColorBrush(Color.Parse("#D0F0D1"));
    private static readonly IBrush FallbackDeletedBrushLight  = new SolidColorBrush(Color.Parse("#F2B8A8"));

    public IBrush? InsertedBrush { get; set; }
    public IBrush? DeletedBrush { get; set; }

    public KnownLayer Layer => KnownLayer.Background; // draw behind selection/text

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        var document = textView.Document;
        if (document is null) return;
        if (textView.VisualLines.Count == 0) return;
        var theme = ThemeResourceResolver.ResolveThemeVariant(textView);
        bool isDark = theme == ThemeVariant.Dark;

        // Use theme-appropriate semantic colors:
        // Dark theme: app subtle success/danger brushes remain darker.
        // Light theme: app subtle success/danger brushes remain lighter.
        var insertedFallback = isDark ? FallbackInsertedBrushDark : FallbackInsertedBrushLight;
        var deletedFallback = isDark ? FallbackDeletedBrushDark : FallbackDeletedBrushLight;

        IBrush insertedBrush = InsertedBrush ?? ThemeResourceResolver.ResolveBrush(AppBrushKeys.DiffInsertedBackground, insertedFallback, theme);
        IBrush deletedBrush = DeletedBrush ?? ThemeResourceResolver.ResolveBrush(AppBrushKeys.DiffDeletedBackground, deletedFallback, theme);

        // Ensure visual lines are realized and avoid double-drawing for wrapped lines
        textView.EnsureVisualLines();
        var processedDocLines = new HashSet<int>();

        foreach (var visualLine in textView.VisualLines)
        {
            // VisualLine may represent a wrapped segment of a single DocumentLine
            DocumentLine docLine = visualLine.FirstDocumentLine;

            // Skip if we've already rendered this document line (in case of wrapping)
            if (!processedDocLines.Add(docLine.LineNumber))
                continue;

            string text = document.GetText(docLine);
            char? marker = text.Length > 0 ? text[0] : null;

            IBrush? brush = marker switch
            {
                '+' => insertedBrush,
                '-' => deletedBrush,
                _ => null,
            };

            if (brush is null)
                continue;

            // Highlight only the actual text content up to the line break (exclude newline)
            // Use AvaloniaEdit's geometry for the document segment to respect tabs/wraps/highlighting
            var segment = new SimpleSegment(docLine.Offset, docLine.Length);
            foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                // Rects are in TextView coordinates already
                drawingContext.FillRectangle(brush, new Rect(rect.X, rect.Y - .5, rect.Width, rect.Height + .5));
            }
        }
    }

}
