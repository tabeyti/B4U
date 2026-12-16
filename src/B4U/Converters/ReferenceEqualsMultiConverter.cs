using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace B4U.Converters;

/// <summary>
/// Compares the first two multi-binding values by reference identity.
/// </summary>
public sealed class ReferenceEqualsMultiConverter : IMultiValueConverter
{
    public static readonly ReferenceEqualsMultiConverter Instance = new();

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        return values.Count >= 2 && ReferenceEquals(values[0], values[1]);
    }
}
