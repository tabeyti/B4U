using B4U.Behaviors;

namespace B4U.Tests.Behaviors;

public sealed class TextEditorZoomWheelBehaviorTests
{
    [Fact]
    public void CalculateNextFontSize_IncreasesByOne_WhenZoomingIn()
    {
        double next = TextEditorZoomWheelBehavior.CalculateNextFontSize(12, 1, 1);

        Assert.Equal(13, next);
    }

    [Fact]
    public void CalculateNextFontSize_ClampsToMinimum_WhenZoomingOutPastLimit()
    {
        double next = TextEditorZoomWheelBehavior.CalculateNextFontSize(1, -1, 1);

        Assert.Equal(1, next);
    }
}
