using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using System;
using System.Globalization;

namespace B4U.Converters;

public sealed class CommandStatusIconConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string status = value as string ?? string.Empty;
        return ResolveIconResourceKey(status switch
        {
            "Running" => "AppIcon.Status.Running",
            "Success" => "AppIcon.Status.SuccessOutline",
            "Warning" => "AppIcon.Status.WarningOutline",
            "Error" => "AppIcon.Status.ErrorOutline",
            "Cancelled" => "AppIcon.Action.Cancel",
            _ => "AppIcon.Status.IdleOutline"
        });
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        BindingOperations.DoNothing;

    private static string ResolveIconResourceKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return key;
        }

        Application? app = Application.Current;
        if (app is null)
        {
            return key;
        }

        if (app.TryGetResource(key, app.ActualThemeVariant, out object? resource)
            && resource is string iconValue
            && !string.IsNullOrWhiteSpace(iconValue))
        {
            return iconValue;
        }

        return key;
    }
}

public sealed class CommandStatusBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string status = value as string ?? string.Empty;
        return status switch
        {
            "Running" => ResolveThemeBrush("AppBrush.Info", "SystemAccentColor"),
            "Success" => ResolveThemeBrush("AppBrush.Success", "SystemAccentColor"),
            "Warning" => ResolveThemeBrush("AppBrush.Warning", "SystemAccentColor"),
            "Error" => ResolveThemeBrush("AppBrush.Danger", "SystemErrorColor", "SystemAccentColor"),
            "Cancelled" => ResolveThemeBrush("AppBrush.Text.Subtle", "SystemBaseMediumColor"),
            _ => ResolveThemeBrush("AppBrush.Warning.Subtle", "SystemAccentColor")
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
