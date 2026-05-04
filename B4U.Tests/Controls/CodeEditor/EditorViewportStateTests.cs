using AvaloniaEdit.Document;
using B4U.Controls.CodeEditor;

namespace B4U.Tests.Controls.CodeEditor;

public sealed class EditorViewportStateTests
{
    [Fact]
    public void ClampTargetLine_ReturnsZero_WhenDocumentIsMissing()
    {
        Assert.Equal(0, EditorViewportState.ClampTargetLine(null, 3));
    }

    [Fact]
    public void ClampTargetLine_ClampsToDocumentBounds()
    {
        TextDocument document = new("one\ntwo\nthree");

        Assert.Equal(1, EditorViewportState.ClampTargetLine(document, 0));
        Assert.Equal(3, EditorViewportState.ClampTargetLine(document, 99));
    }
}
