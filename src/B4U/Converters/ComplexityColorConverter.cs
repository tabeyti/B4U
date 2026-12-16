using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace B4U.Converters;

/// <summary>
/// Converts a complexity score (int) to a color temperature brush.
/// Green (low) → Yellow → Orange → Red (high).
/// Thresholds: 0-10 green, 10-50 yellow, 50-200 orange, 200+ red.
/// </summary>
public sealed class ComplexityColorConverter : IValueConverter
{
    public static readonly ComplexityColorConverter Instance = new();

    private static readonly IBrush Green = new SolidColorBrush(Color.FromRgb(76, 175, 80));
    private static readonly IBrush Yellow = new SolidColorBrush(Color.FromRgb(255, 193, 7));
    private static readonly IBrush Orange = new SolidColorBrush(Color.FromRgb(255, 152, 0));
    private static readonly IBrush Red = new SolidColorBrush(Color.FromRgb(244, 67, 54));

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        int score = value is int i ? i : 0;

        return score switch
        {
            <= 10 => Green,
            <= 50 => Yellow,
            <= 200 => Orange,
            _ => Red
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
