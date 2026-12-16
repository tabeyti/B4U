using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using AvaloniaEdit.Rendering;
using System.Text.RegularExpressions;

namespace B4U.Common;


public sealed class DiffHeaderElementGenerator : VisualLineElementGenerator
{
    // regex for "@@ -113,13 +113,11 @@"
    private static readonly Regex ChunkHeader =
        new(@"^@@\s+-(\d+),(\d+)\s+\+(\d+),(\d+)\s+@@", RegexOptions.Compiled);

    public override int GetFirstInterestedOffset(int startOffset)
    {
        var doc = CurrentContext.Document;
        var line = doc.GetLineByOffset(startOffset);

        // Only act when the generator is queried at *exactly* the start of the line
        if (startOffset != line.Offset)
            return -1;

        string text = doc.GetText(line);

        return ChunkHeader.IsMatch(text)
               ? line.Offset        // valid (== startOffset)
               : -1;                // not a chunk header
    }

    public override VisualLineElement? ConstructElement(int offset)
    {
        var line = CurrentContext.Document.GetLineByOffset(offset);
        string text = CurrentContext.Document.GetText(line);

        var m = ChunkHeader.Match(text);
        if (!m.Success) return null;

        // build the UI element to replace the header text
        int left = int.Parse(m.Groups[1].Value);
        var right= left + int.Parse(m.Groups[2].Value) - 1;

        // Create a banner with the line numbers for the next chunk
        var banner = new Border
        {
            Padding = new Thickness(4, 0),
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = new TextBlock
            {
                Text = $"Lines {left} → {right}",
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeight.ExtraLight
            }
        };
        banner.Bind(Border.BackgroundProperty, new DynamicResourceExtension("AppBrush.Surface.Secondary"));
        banner.IsHitTestVisible = false;
        banner.Focusable = false;

        // ── Stretch banner to full editor width ───────────────────────────
        var tv = CurrentContext.TextView;
        if (tv is { }){
            // set initial width
            banner.MinWidth = tv.Bounds.Width;

            // keep it updated on resize / margin toggles
            tv.GetObservable(Visual.BoundsProperty).Subscribe(b => banner.MinWidth = b.Width);
        }

        // 1) lengthToReplace = full line length incl. newline
        // 2) construct InlineObjectElement to host the control

        int lengthToReplace = line.Length;
        return new InlineObjectElement(lengthToReplace, banner);
    }
}
