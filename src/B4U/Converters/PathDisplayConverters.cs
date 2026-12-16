using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace B4U.Converters;

public static class PathDisplayConverters
{
    public static readonly IMultiValueConverter ToLeadingEllipsis =
        new PathStartEllipsisConverter();
}

/// <summary>
/// Trims text from the beginning and prefixes an ellipsis so the trailing portion stays visible.
/// This is path-aware and tries to preserve the filename when the input looks like a path.
/// </summary>
public sealed class PathStartEllipsisConverter : IMultiValueConverter, IValueConverter
{
    private const string Ellipsis = "...";
    private const double AverageCharacterWidthFactor = 0.58;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is string text
            ? Ellipsize(text, GetMaximumVisibleCharacters(parameter, text.Length))
            : string.Empty;
    }

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count == 0 || values[0] is not string text)
        {
            return string.Empty;
        }

        int maximumVisibleCharacters = GetMaximumVisibleCharacters(values, parameter, text.Length);
        return Ellipsize(text, maximumVisibleCharacters);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Avalonia.Data.BindingOperations.DoNothing;

    private static int GetMaximumVisibleCharacters(IList<object?> values, object? parameter, int textLength)
    {
        if (parameter is int explicitMaxCharacters)
        {
            return explicitMaxCharacters;
        }

        if (parameter is double explicitMaxCharactersAsDouble)
        {
            return (int)Math.Floor(explicitMaxCharactersAsDouble);
        }

        double availableWidth = values.Count > 1 && values[1] is double width ? width : 0d;
        double fontSize = values.Count > 2 && values[2] is double size && size > 0d ? size : 12d;

        if (availableWidth <= 0d)
        {
            return textLength;
        }

        int estimatedCharacters = (int)Math.Floor(availableWidth / Math.Max(1d, fontSize * AverageCharacterWidthFactor));
        return Math.Max(estimatedCharacters, 3);
    }

    private static int GetMaximumVisibleCharacters(object? parameter, int textLength)
    {
        if (parameter is int explicitMaxCharacters)
        {
            return explicitMaxCharacters;
        }

        if (parameter is double explicitMaxCharactersAsDouble)
        {
            return (int)Math.Floor(explicitMaxCharactersAsDouble);
        }

        return textLength;
    }

    private static string Ellipsize(string text, int maximumVisibleCharacters)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (maximumVisibleCharacters <= Ellipsis.Length)
        {
            return Ellipsis;
        }

        if (text.Length <= maximumVisibleCharacters)
        {
            return text;
        }

        int ellipsisAndTailBudget = maximumVisibleCharacters - Ellipsis.Length;
        int pathEndIndex = FindTrailingProgressDetailsStart(text);

        if (pathEndIndex >= 0)
        {
            string pathPart = text[..pathEndIndex];
            string trailingPart = text[pathEndIndex..];
            int pathBudget = ellipsisAndTailBudget - trailingPart.Length;

            if (pathBudget <= 0)
            {
                return Ellipsis + trailingPart;
            }

            return Ellipsis + TrimPathSuffix(pathPart, pathBudget) + trailingPart;
        }

        return Ellipsis + TrimPathSuffix(text, ellipsisAndTailBudget);
    }

    private static int FindTrailingProgressDetailsStart(string text)
    {
        if (text.Length < 4 || text[^1] != ')')
        {
            return -1;
        }

        int openParenIndex = text.LastIndexOf(" (", StringComparison.Ordinal);
        return openParenIndex > 0 ? openParenIndex : -1;
    }

    private static string TrimPathSuffix(string text, int visibleCharacters)
    {
        if (visibleCharacters <= 0)
        {
            return string.Empty;
        }

        if (text.Length <= visibleCharacters)
        {
            return text;
        }

        int minimumStartIndex = text.Length - visibleCharacters;
        int startIndex = FindFirstBoundaryAtOrAfter(text, minimumStartIndex);

        if (startIndex >= 0)
        {
            return text[startIndex..];
        }

        return text[^visibleCharacters..];
    }

    private static int FindFirstBoundaryAtOrAfter(string text, int minimumStartIndex)
    {
        for (int index = 0; index < text.Length; index++)
        {
            char current = text[index];
            if (current is '\\' or '/')
            {
                int candidateStart = index + 1;
                if (candidateStart >= minimumStartIndex)
                {
                    return candidateStart;
                }
            }
        }

        return -1;
    }
}
