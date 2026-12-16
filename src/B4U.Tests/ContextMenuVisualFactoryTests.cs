using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using B4U.Common;
using B4U.Services.ContextMenus;

namespace B4U.Tests;

public sealed class ContextMenuVisualFactoryTests
{
    private const string ForegroundKey = "ContextMenuVisualFactoryTests.Foreground";

    [AvaloniaFact]
    public void CreateMenuItem_WithForegroundResourceKey_AppliesForeground()
    {
        AssertResolvedForeground(() => ContextMenuVisualFactory.CreateMenuItem(
            "Delete",
            icon: null,
            isEnabled: true,
            foregroundResourceKey: ForegroundKey).Foreground);
    }

    [AvaloniaFact]
    public void ToMenuIcon_WithForegroundResourceKey_AppliesForeground()
    {
        AssertResolvedForeground(() => ContextMenuVisualFactory
            .ToMenuIcon(AppIconKeys.ActionDelete, ForegroundKey)
            .GetValue(TextElement.ForegroundProperty));
    }

    private static void AssertResolvedForeground(Func<IBrush?> getForeground)
    {
        // A missing resource yields a non-null transparent fallback.
        var resources = Application.Current!.Resources;
        resources.Add(ForegroundKey, Brushes.Crimson);
        try
        {
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(getForeground());
            Assert.Equal(Colors.Crimson, brush.Color);
        }
        finally
        {
            resources.Remove(ForegroundKey);
        }
    }
}
