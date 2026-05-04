using Avalonia.Controls;
using AvaloniaEdit.Rendering;

namespace B4U.Common;

/// <summary>
/// Visually hides the leading '+' or '-' marker at the start of each diff line
/// without modifying the underlying document. This preserves all existing logic
/// that relies on those characters (background rendering, line numbers, minimap, etc.).
/// </summary>
public sealed class DiffMarkerHiderElementGenerator : VisualLineElementGenerator
{
    public override int GetFirstInterestedOffset(int startOffset)
    {
        var doc = CurrentContext.Document;
        var line = doc.GetLineByOffset(startOffset);

        // Only consider exactly at line start
        if (startOffset != line.Offset)
            return -1;
        if (line.Length == 0)
            return -1;

        char c = doc.GetCharAt(line.Offset);
        // Skip chunk headers (start with '@@') so the header generator can replace the whole line
        if (c == '@')
            return -1;
        // Hide the first column marker: '+', '-', or a single leading space
        return (c == '+' || c == '-' || c == ' ') ? line.Offset : -1;
    }

    public override VisualLineElement? ConstructElement(int offset)
    {
        // Replace exactly 1 character (the leading '+' or '-') with a zero-width inline object
        var placeholder = new Control
        {
            Width = 0,
            MinWidth = 0,
            MaxWidth = 0,
            IsHitTestVisible = false,
            Focusable = false,
        };
        return new InlineObjectElement(1, placeholder);
    }
}
