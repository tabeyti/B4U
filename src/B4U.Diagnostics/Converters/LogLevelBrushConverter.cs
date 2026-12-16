using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using B4U.Diagnostics.Core.Models;

namespace B4U.Diagnostics.Converters;

/// <summary>
/// Maps diagnostic log levels to compact badge colors.
/// </summary>
public sealed class LogLevelBrushConverter : IValueConverter
{
    public static readonly LogLevelBrushConverter Background = new(LogLevelBrushKind.Background);
    public static readonly LogLevelBrushConverter Foreground = new(LogLevelBrushKind.Foreground);

    private readonly LogLevelBrushKind _kind;

    private LogLevelBrushConverter(LogLevelBrushKind kind)
    {
        _kind = kind;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        DiagnosticLogLevel level = value is DiagnosticLogLevel typedLevel
            ? typedLevel
            : DiagnosticLogLevel.Unknown;

        return _kind == LogLevelBrushKind.Background
            ? GetBackground(level)
            : GetForeground(level);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    private static IBrush GetBackground(DiagnosticLogLevel level) =>
        level switch
        {
            DiagnosticLogLevel.Fatal => new SolidColorBrush(Color.Parse("#7F1D1D")),
            DiagnosticLogLevel.Error => new SolidColorBrush(Color.Parse("#991B1B")),
            DiagnosticLogLevel.Warning => new SolidColorBrush(Color.Parse("#92400E")),
            DiagnosticLogLevel.Information => new SolidColorBrush(Color.Parse("#1E3A8A")),
            DiagnosticLogLevel.Debug => new SolidColorBrush(Color.Parse("#334155")),
            DiagnosticLogLevel.Verbose => new SolidColorBrush(Color.Parse("#3F3F46")),
            _ => new SolidColorBrush(Color.Parse("#30333A"))
        };

    private static IBrush GetForeground(DiagnosticLogLevel level) =>
        level switch
        {
            DiagnosticLogLevel.Warning => new SolidColorBrush(Color.Parse("#FEF3C7")),
            DiagnosticLogLevel.Fatal or DiagnosticLogLevel.Error => new SolidColorBrush(Color.Parse("#FEE2E2")),
            DiagnosticLogLevel.Information => new SolidColorBrush(Color.Parse("#DBEAFE")),
            DiagnosticLogLevel.Debug => new SolidColorBrush(Color.Parse("#E2E8F0")),
            DiagnosticLogLevel.Verbose => new SolidColorBrush(Color.Parse("#E4E4E7")),
            _ => new SolidColorBrush(Color.Parse("#E7EAF0"))
        };

    private enum LogLevelBrushKind
    {
        Background,
        Foreground
    }
}
