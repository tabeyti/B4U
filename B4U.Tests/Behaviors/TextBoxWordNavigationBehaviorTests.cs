using Avalonia.Controls;
using Avalonia.Input;
using B4U.Behaviors;

namespace B4U.Tests.Behaviors;

public sealed class TextBoxWordNavigationBehaviorTests
{
    [Fact]
    public void IsWordNavigationGesture_ReturnsTrue_ForControlOrAltPlusLeftAndRight()
    {
        Assert.True(TextBoxWordNavigationBehavior.IsWordNavigationGesture(KeyModifiers.Control, Key.Left));
        Assert.True(TextBoxWordNavigationBehavior.IsWordNavigationGesture(KeyModifiers.Alt, Key.Right));
    }

    [Fact]
    public void IsWordNavigationGesture_ReturnsFalse_WhenWordModifierIsMissing()
    {
        Assert.False(TextBoxWordNavigationBehavior.IsWordNavigationGesture(KeyModifiers.None, Key.Left));
        Assert.False(TextBoxWordNavigationBehavior.IsWordNavigationGesture(KeyModifiers.Shift, Key.Right));
    }

    [Fact]
    public void GetPreviousWordBoundary_JumpsToStartOfPreviousWord()
    {
        int boundary = TextBoxWordNavigationBehavior.GetPreviousWordBoundary("alpha beta", 6);

        Assert.Equal(0, boundary);
    }

    [Fact]
    public void GetNextWordBoundary_JumpsToStartOfNextWordOrEndOfCurrentWord()
    {
        int fromWordStart = TextBoxWordNavigationBehavior.GetNextWordBoundary("alpha beta", 6);
        int fromSeparator = TextBoxWordNavigationBehavior.GetNextWordBoundary("alpha beta", 5);

        Assert.Equal(10, fromWordStart);
        Assert.Equal(6, fromSeparator);
    }

    [Fact]
    public void GetSelectionAnchor_UsesOppositeSelectionEdgeWhenCaretMatchesOneSide()
    {
        int anchor = TextBoxWordNavigationBehavior.GetSelectionAnchor(2, 8, 8, 10);

        Assert.Equal(2, anchor);
    }
}
