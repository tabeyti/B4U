using AvaloniaEdit;
using AvaloniaEdit.Document;
using System;

namespace B4U.Controls.CodeEditor;

/// <summary>
/// Captures the visible editor viewport so it can be restored after a text refresh.
/// </summary>
public readonly record struct EditorViewportState(int CaretLine, double VerticalOffset, double HorizontalOffset)
{
    public static EditorViewportState Capture(TextEditor editor)
    {
        return new EditorViewportState(
            editor.TextArea.Caret.Line,
            editor.VerticalOffset,
            editor.HorizontalOffset);
    }

    public static void Restore(TextEditor editor, EditorViewportState viewportState)
    {
        TextDocument? document = editor.Document;
        if (document == null || document.LineCount == 0)
        {
            return;
        }

        int clampedCaretLine = Math.Clamp(viewportState.CaretLine, 1, document.LineCount);
        editor.TextArea.Caret.Position = new TextViewPosition(clampedCaretLine, 1);
        editor.ScrollToVerticalOffset(viewportState.VerticalOffset);
        editor.ScrollToHorizontalOffset(viewportState.HorizontalOffset);
    }

    public static int ClampTargetLine(TextDocument? document, int targetLine)
    {
        if (document == null || document.LineCount == 0)
        {
            return 0;
        }

        return Math.Clamp(targetLine, 1, document.LineCount);
    }
}
