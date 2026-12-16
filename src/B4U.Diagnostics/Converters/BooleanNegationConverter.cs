using System.Globalization;
using Avalonia.Data.Converters;

namespace B4U.Diagnostics.Converters;

/// <summary>
/// Inverts boolean values for simple visibility bindings.
/// </summary>
public sealed class BooleanNegationConverter : IValueConverter
{
    public static readonly BooleanNegationConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is bool boolValue && !boolValue;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is bool boolValue && !boolValue;
    }
}
