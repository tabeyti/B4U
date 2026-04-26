using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace B4U.Common;

public static class ThemeResourceResolver
{
    public static ThemeVariant? ResolveThemeVariant(Visual? visual)
    {
        return TopLevel.GetTopLevel(visual)?.ActualThemeVariant ?? Application.Current?.ActualThemeVariant;
    }

    public static IBrush ResolveBrush(string key, IBrush fallback, ThemeVariant? theme = null)
    {
        Application? app = Application.Current;
        if (app is not null && app.TryGetResource(key, theme ?? app.ActualThemeVariant, out object? resource))
        {
            if (resource is IBrush brush)
            {
                return brush;
            }

            if (resource is Color color)
            {
                return new SolidColorBrush(color);
            }
        }

        return fallback;
    }

    public static IBrush ResolveBrushWithOpacity(string key, double opacity, IBrush fallback, ThemeVariant? theme = null)
    {
        Application? app = Application.Current;
        if (app is not null && app.TryGetResource(key, theme ?? app.ActualThemeVariant, out object? resource))
        {
            if (resource is ISolidColorBrush solid)
            {
                return new SolidColorBrush(solid.Color, opacity);
            }

            if (resource is Color color)
            {
                return new SolidColorBrush(color, opacity);
            }
        }

        return fallback;
    }
}
