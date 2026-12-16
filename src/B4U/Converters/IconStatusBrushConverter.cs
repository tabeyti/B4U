using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using System;
using System.Globalization;

namespace B4U.Converters;

/// <summary>
/// Maps semantic status icon resource keys to themed foreground brushes.
/// </summary>
public sealed class IconStatusBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string iconKey = value as string ?? string.Empty;

        return iconKey switch
        {
            "AppIcon.Status.Approved" => ResolveThemeBrush("AppBrush.Success", "SystemAccentColor"),
            "AppIcon.Status.Alert" => ResolveThemeBrush("AppBrush.Warning", "SystemAccentColor"),
            "AppIcon.Status.InfoOutline" => ResolveThemeBrush("AppBrush.Info", "SystemAccentColor"),
            "AppIcon.Status.WarningOutline" => ResolveThemeBrush("AppBrush.Warning", "SystemAccentColor"),
            "AppIcon.Status.ErrorOutline" => ResolveThemeBrush("AppBrush.Danger", "SystemErrorColor", "SystemAccentColor"),
            _ => ResolveThemeBrush("AppBrush.Text.Tertiary", "SystemBaseMediumColor")
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;

    private static object ResolveThemeBrush(params string[] resourceKeys)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return BindingOperations.DoNothing;
        }

        foreach (string key in resourceKeys)
        {
            if (!app.TryGetResource(key, app.ActualThemeVariant, out object? resource))
            {
                continue;
            }

            if (resource is IBrush brush)
            {
                return brush;
            }

            if (resource is Color color)
            {
                return new SolidColorBrush(color);
            }
        }

        return BindingOperations.DoNothing;
    }
}
