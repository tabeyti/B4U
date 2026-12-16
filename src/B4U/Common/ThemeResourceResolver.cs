using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace B4U.Common;

public static class ThemeResourceResolver
{
    public static ThemeVariant? ResolveThemeVariant(Visual? visual)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return TopLevel.GetTopLevel(visual)?.ActualThemeVariant ?? Application.Current?.ActualThemeVariant;
        }

        // Off UI thread - safely return default theme variant to avoid cross-thread access
        return ThemeVariant.Default;
    }

    public static IBrush ResolveBrush(string key, IBrush fallback, ThemeVariant? theme = null)
    {
        Application? app = Application.Current;
        ThemeVariant? effectiveTheme = ResolveApplicationThemeVariant(app, theme);
        if (app is not null && app.TryGetResource(key, effectiveTheme, out object? resource))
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
        ThemeVariant? effectiveTheme = ResolveApplicationThemeVariant(app, theme);
        if (app is not null && app.TryGetResource(key, effectiveTheme, out object? resource))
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

    public static double ResolveDouble(string key, double fallback)
    {
        Application? app = Application.Current;
        ThemeVariant? effectiveTheme = ResolveApplicationThemeVariant(app, null);
        if (app is not null && app.TryGetResource(key, effectiveTheme, out object? resource))
        {
            if (resource is double d) return d;
            if (resource is float f) return f;
            if (resource is int i) return i;
        }

        return fallback;
    }

    /// <summary>
    /// Resolves an AppIcon.* resource key to the underlying icon-provider value (e.g. "mdi-refresh").
    /// If the key cannot be resolved, the original value is returned unchanged so that raw
    /// mdi-* strings still work as a passthrough.
    /// </summary>
    public static string ResolveIcon(string iconKey)
    {
        if (string.IsNullOrWhiteSpace(iconKey)) return iconKey;

        Application? app = Application.Current;
        ThemeVariant? theme = ResolveApplicationThemeVariant(app, null);
        if (app is not null
            && app.TryGetResource(iconKey, theme, out object? resource)
            && resource is string resolved)
        {
            return resolved;
        }

        return iconKey;
    }

    private static ThemeVariant? ResolveApplicationThemeVariant(Application? app, ThemeVariant? theme)
    {
        if (theme is not null)
        {
            return theme;
        }

        if (app is null)
        {
            return null;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            return app.ActualThemeVariant;
        }

        // Off UI thread - safely return default theme variant to avoid cross-thread access
        // This is acceptable for test scenarios and background operations
        return ThemeVariant.Default;
    }
}
