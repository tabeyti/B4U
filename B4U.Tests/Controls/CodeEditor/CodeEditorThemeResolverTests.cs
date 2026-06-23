using Avalonia.Styling;
using B4U.Controls.CodeEditor;
using Semi.Avalonia;
using TextMateSharp.Grammars;

namespace B4U.Tests.Controls.CodeEditor;

public sealed class CodeEditorThemeResolverTests
{
    [Theory]
    [MemberData(nameof(LightThemes))]
    public void ResolveTextMateTheme_ReturnsLightPlus_ForLightApplicationThemes(ThemeVariant? theme)
    {
        ThemeName result = CodeEditorThemeResolver.ResolveTextMateTheme(theme);

        Assert.Equal(ThemeName.LightPlus, result);
    }

    [Theory]
    [MemberData(nameof(DarkThemes))]
    public void ResolveTextMateTheme_ReturnsDarkPlus_ForDarkApplicationThemes(ThemeVariant? theme)
    {
        ThemeName result = CodeEditorThemeResolver.ResolveTextMateTheme(theme);

        Assert.Equal(ThemeName.DarkPlus, result);
    }

    [Fact]
    public void ResolveTextMateTheme_ReturnsDarkPlus_WhenThemeIsMissing()
    {
        ThemeName result = CodeEditorThemeResolver.ResolveTextMateTheme(null);

        Assert.Equal(ThemeName.DarkPlus, result);
    }

    public static TheoryData<ThemeVariant?> LightThemes()
    {
        return new TheoryData<ThemeVariant?>
        {
            ThemeVariant.Light,
            ThemeVariant.Default,
            SemiTheme.Desert,
        };
    }

    public static TheoryData<ThemeVariant?> DarkThemes()
    {
        return new TheoryData<ThemeVariant?>
        {
            ThemeVariant.Dark,
            SemiTheme.Aquatic,
            SemiTheme.Dusk,
            SemiTheme.NightSky,
        };
    }
}
