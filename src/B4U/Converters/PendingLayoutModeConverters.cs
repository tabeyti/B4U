using Avalonia;
using Avalonia.Data.Converters;
using B4U.ViewModels.Tools.Pending;

namespace B4U.Converters;

/// <summary>
/// Static converters for Pending tool layout modes.
/// </summary>
public static class PendingLayoutModeConverters
{
    public static readonly IValueConverter ToIcon =
        new FuncValueConverter<PendingLayoutMode, string>(mode => ResolveIconResourceKey(mode switch
        {
            PendingLayoutMode.Split => "AppIcon.Pending.Layout.Split",
            PendingLayoutMode.Changelists => "AppIcon.Pending.Layout.Changelists",
            PendingLayoutMode.Details => "AppIcon.Pending.Layout.Details",
            _ => "AppIcon.Status.Help"
        }));

    public static readonly IValueConverter ToLabel =
        new FuncValueConverter<PendingLayoutMode, string>(mode => mode switch
        {
            PendingLayoutMode.Split => "Split",
            PendingLayoutMode.Changelists => "Changelists",
            PendingLayoutMode.Details => "Details",
            _ => mode.ToString()
        });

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
