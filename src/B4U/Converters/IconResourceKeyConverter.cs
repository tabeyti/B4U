using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace B4U.Converters;

/// <summary>
/// Resolves an app-owned icon resource key to the underlying provider icon value.
/// If the resource does not exist, the original value is returned unchanged.
/// </summary>
public sealed class IconResourceKeyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string iconKey || string.IsNullOrWhiteSpace(iconKey))
        {
            return value;
        }

        if (Application.Current?.TryGetResource(iconKey, Application.Current.ActualThemeVariant, out object? resource) == true
            && resource is string resolvedIcon)
        {
            return resolvedIcon;
        }

        return iconKey;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
