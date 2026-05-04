using Avalonia.Controls;
using Avalonia.Controls.Documents;
using B4U.Services.ContextMenus;
using MenuItem = Avalonia.Controls.MenuItem;

namespace B4U.Tests;

public sealed class ContextMenuVisualFactoryTests
{
    [Fact]
    public void CreateMenuItem_WithForegroundResourceKey_AppliesForeground()
    {
        AvaloniaTestHelper.Run(() =>
        {
            MenuItem item = ContextMenuVisualFactory.CreateMenuItem(
                "Delete",
                icon: null,
                isEnabled: true,
                foregroundResourceKey: "SemiColorDanger");

            Assert.NotNull(item.Foreground);
        });
    }

    [Fact]
    public void ToMenuIcon_WithForegroundResourceKey_AppliesForeground()
    {
        AvaloniaTestHelper.Run(() =>
        {
            Control icon = ContextMenuVisualFactory.ToMenuIcon("mdi-delete", "SemiColorDanger");

            Assert.NotNull(icon.GetValue(TextElement.ForegroundProperty));
        });
    }
}
