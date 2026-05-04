using Avalonia;
using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace B4U.Converters;

/// <summary>
/// Converts boolean to Thickness for indenting grouped items
/// </summary>
public class BoolToMarginConverter : IValueConverter
{
    public static readonly BoolToMarginConverter Instance = new();
    
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isGrouped && isGrouped)
        {
            // Indent grouped items by 24 pixels from left, keep normal margins elsewhere
            return new Thickness(24, 2, 0, 2);
        }
        
        // Normal margin for ungrouped items
        return new Thickness(0, 2, 0, 2);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
