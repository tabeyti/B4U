using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace B4U.Diagnostics.Converters;

/// <summary>
/// Maps telemetry severity names to card brushes.
/// </summary>
public sealed class TelemetrySeverityBrushConverter : IValueConverter
{
    public static readonly TelemetrySeverityBrushConverter Border = new(TelemetrySeverityBrushKind.Border);
    public static readonly TelemetrySeverityBrushConverter Background = new(TelemetrySeverityBrushKind.Background);

    private readonly TelemetrySeverityBrushKind _kind;

    private TelemetrySeverityBrushConverter(TelemetrySeverityBrushKind kind)
    {
        _kind = kind;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string severity = value as string ?? "Normal";
        return _kind == TelemetrySeverityBrushKind.Border
            ? GetBorder(severity)
            : GetBackground(severity);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    private static IBrush GetBorder(string severity) =>
        severity switch
        {
            "Critical" => new SolidColorBrush(Color.Parse("#EF4444")),
            "Warning" => new SolidColorBrush(Color.Parse("#F59E0B")),
            _ => new SolidColorBrush(Color.Parse("#33363D"))
        };

    private static IBrush GetBackground(string severity) =>
        severity switch
        {
            "Critical" => new SolidColorBrush(Color.Parse("#331B1B")),
            "Warning" => new SolidColorBrush(Color.Parse("#332817")),
            _ => new SolidColorBrush(Color.Parse("#25262A"))
        };

    private enum TelemetrySeverityBrushKind
    {
        Border,
        Background
    }
}
