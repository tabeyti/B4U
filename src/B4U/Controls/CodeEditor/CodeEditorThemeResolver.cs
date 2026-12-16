using Avalonia.Styling;
using Semi.Avalonia;
using TextMateSharp.Grammars;

namespace B4U.Controls.CodeEditor;

internal static class CodeEditorThemeResolver
{
    public static ThemeName ResolveTextMateTheme(ThemeVariant? theme)
    {
        return IsLightCodeTheme(theme) ? ThemeName.LightPlus : ThemeName.DarkPlus;
    }

    private static bool IsLightCodeTheme(ThemeVariant? theme)
    {
        return Equals(theme, ThemeVariant.Light)
            || Equals(theme, ThemeVariant.Default)
            || Equals(theme, SemiTheme.Desert);
    }
}
