using Avalonia;
using Avalonia.Data.Converters;
using B4U.ViewModels.Tools;
using System;

namespace B4U.Converters;

/// <summary>
/// Static converters for NavViewMode enum values.
/// </summary>
public static class NavViewModeConverters
{
    /// <summary>
    /// Converts a NavViewMode to its corresponding icon string.
    /// </summary>
    public static readonly IValueConverter ToIcon =
        new FuncValueConverter<NavViewMode, string>(mode => ResolveIconResourceKey(mode switch
        {
            NavViewMode.Depot => "AppIcon.Nav.Mode.Depot",
            NavViewMode.Workspace => "AppIcon.Nav.Mode.Workspace",
            _ => "AppIcon.Status.Help"
        }));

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
