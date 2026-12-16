using Avalonia.Data.Converters;
using Avalonia.Media;
using System;
using System.Globalization;

namespace B4U.Converters;

public class HsvToBrushConverter : IValueConverter
{
    public static readonly BoolToCharConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string s && s != null && HsvColor.TryParse(s, out HsvColor hsvColor))
        {
            return new SolidColorBrush(hsvColor.ToRgb(), hsvColor.A);
        }

        if (value is HsvColor hsv)
        {
            return new SolidColorBrush(hsv.ToRgb(), hsv.A);
        }
        return null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}