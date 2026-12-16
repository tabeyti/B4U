using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Semi.Avalonia;

namespace B4U.Tests;

public sealed class HighContrastListBoxTests
{
    [AvaloniaFact]
    public void ListBoxSelectionResources_UseMatchingHighlightAndTextInEveryHighContrastTheme()
    {
        var window = new Window();
        var baseUri = new Uri("avares://B4U.UI/");
        window.Styles.Add(new SemiTheme());
        window.Styles.Add(new StyleInclude(baseUri) { Source = new Uri(baseUri, "Styles/SemiOverrides.axaml") });

        try
        {
            foreach (var theme in new[] { SemiTheme.Aquatic, SemiTheme.Desert, SemiTheme.Dusk, SemiTheme.NightSky })
            {
                Color highlight = FindColor("SemiColorHighlight");
                Assert.Equal(byte.MaxValue, highlight.A);
                Assert.Equal(highlight, FindColor("ListBoxItemSelectedBackground"));
                Assert.Equal(highlight, FindColor("ListBoxItemSelectedPointeroverBackground"));
                Assert.Equal(FindColor("SemiColorHighlightText"), FindColor("ListBoxItemSelectedForeground"));

                Color FindColor(string key)
                {
                    Assert.True(window.TryFindResource(key, theme, out var value));
                    return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
                }
            }
        }
        finally
        {
            window.Close();
        }
    }
}
