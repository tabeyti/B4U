using System;
using System.Globalization;
using Avalonia.Data.Converters;
using B4U.UI.Controls;

namespace B4U.Converters;

/// <summary>
/// Converts shell bar overflow-only state to the shared toolbar overflow mode.
/// </summary>
public sealed class ShellBarOverflowModeConverter : IValueConverter
{
    /// <summary>
    /// Gets the singleton converter instance.
    /// </summary>
    public static readonly ShellBarOverflowModeConverter Instance = new();

    /// <inheritdoc/>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is true ? OverflowMode.Always : OverflowMode.AsNeeded;
    }

    /// <inheritdoc/>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException("Shell bar overflow mode conversion is one-way.");
    }
}
