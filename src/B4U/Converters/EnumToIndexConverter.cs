using System;
using System.Globalization;
using Avalonia.Data.Converters;
using B4U.ViewModels.Tools.Pending;

namespace B4U.Converters;

/// <summary>
/// Two-way converter between enum values and their integer index.
/// Works with any enum type by converting to/from the underlying int value.
/// </summary>
public class EnumToIndexConverter : IValueConverter
{
    public static readonly EnumToIndexConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is Enum enumValue)
        {
            return System.Convert.ToInt32(enumValue);
        }
        return 0;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int index)
        {
            // For PendingSortMode specifically
            if (targetType == typeof(PendingSortMode))
            {
                return (PendingSortMode)index;
            }
            
            // Generic enum conversion
            if (targetType.IsEnum)
            {
                return Enum.ToObject(targetType, index);
            }
        }
        return null;
    }
}
