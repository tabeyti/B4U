using Avalonia.Headless.XUnit;
using Xunit;

namespace B4U.Tests;

public sealed class IconButtonTests
{
    [AvaloniaFact]
    public void CompatibilityControl_UsesSharedStyleAndVisibleDefaultSize()
    {
        var control = new B4U.Controls.IconButton();

        Assert.Equal(typeof(B4U.UI.Controls.IconButton), control.StyleKey);
        Assert.True(control.IconSize > 0);
    }
}
