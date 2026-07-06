using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using B4U.Common;
using B4U.Core.Extensions;
using B4U.ViewModels;

namespace B4U.Converters;

public static class CommonStaticConverters
{
    public static readonly IValueConverter ToSizeString =
        new FuncValueConverter<long?, string>((value) =>
            null == value ? string.Empty : value.BytesToString());

    public static readonly IValueConverter IsNotNull =
        new FuncValueConverter<object?, bool>((value) => null != value);

    public static readonly IValueConverter IsNull =
        new FuncValueConverter<object?, bool>((value) => null == value);

    public static readonly IValueConverter IsNotEmpty =
        new FuncValueConverter<IList?, bool>((value) => null != value && value.Count > 0);
}

/// <summary>
/// Converts a boolean to one of two strings based on the parameter.
/// Parameter format: "TrueValue|FalseValue"
/// </summary>
public class BoolToStringConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not bool boolValue || parameter is not string paramString)
            return null;

        var parts = paramString.Split('|');
        if (parts.Length != 2)
            return null;

        return boolValue ? parts[0] : parts[1];
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts a boolean to one of two icon values based on the parameter.
/// Parameter format: "TrueIcon|FalseIcon"
/// </summary>
public class BoolToIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not bool boolValue || parameter is not string paramString)
            return null;

        var parts = paramString.Split('|');
        if (parts.Length != 2)
            return null;

        return boolValue ? parts[0] : parts[1];
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts a hex color string (e.g., "#4472C4") or AppBrush resource key to a brush.
/// </summary>
public class StringToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string colorString || string.IsNullOrWhiteSpace(colorString))
            return null;

        if (colorString.StartsWith("AppBrush.", StringComparison.Ordinal))
        {
            return ThemeResourceResolver.ResolveBrush(colorString, Brushes.DodgerBlue);
        }

        try
        {
            var color = Color.Parse(colorString);
            return new SolidColorBrush(color);
        }
        catch
        {
            return null;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
