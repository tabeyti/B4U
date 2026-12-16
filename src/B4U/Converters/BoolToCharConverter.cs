using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace B4U.Converters
{
    /// <summary>
    /// Converts a boolean value to a password character ('*' for true, null char for false).
    /// Used for toggling password mode in TextBox controls.
    /// </summary>
    public class BoolToCharConverter : IValueConverter
    {
        public static readonly BoolToCharConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is bool isPassword && isPassword)
            {
                return '*';
            }
            
            return '\0'; // Null character means no password masking
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException("BoolToCharConverter does not support two-way binding");
        }
    }
}
