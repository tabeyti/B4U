using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace B4U.Converters;

public class FirstLineOnlyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string s || string.IsNullOrWhiteSpace(s))
        {
            return string.Empty;
        }
        return s.Split('\n')[0].Substring(0, Math.Min(100, s.Split('\n')[0].Length)) + "...";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => 
        Avalonia.Data.BindingOperations.DoNothing;
}