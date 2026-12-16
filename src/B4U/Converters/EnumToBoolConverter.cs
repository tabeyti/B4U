using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace B4U.Converters;

/// <summary>
/// Two-way converter between enum values and boolean for RadioButton binding.
/// Use with ConverterParameter set to the enum value name (e.g., "Head", "Changelist").
/// </summary>
public class EnumToBoolConverter : IValueConverter
{
    public static readonly EnumToBoolConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null || parameter is null)
        {
            return false;
        }

        string parameterString = parameter.ToString() ?? string.Empty;
        
        if (value is Enum enumValue)
        {
            return enumValue.ToString().Equals(parameterString, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool boolValue && boolValue && parameter is not null)
        {
            string parameterString = parameter.ToString() ?? string.Empty;
            
            if (targetType.IsEnum)
            {
                return Enum.Parse(targetType, parameterString, ignoreCase: true);
            }
        }

        return Avalonia.Data.BindingOperations.DoNothing;
    }
}
