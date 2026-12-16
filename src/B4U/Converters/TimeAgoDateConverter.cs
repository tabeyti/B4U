using Avalonia.Data.Converters;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using B4U.Core.Extensions;

namespace B4U.Converters;

public class TimeAgoDateConverter : IValueConverter
{
    public static readonly TimeAgoDateConverter Instance = new();

    public static string GetTimeSinceString(DateTime timestamp)
    {
        // If we have a min time value, don't display anything
        if (timestamp == DateTime.MinValue) return string.Empty;

        timestamp = timestamp.ToLocalTime(); // ensure local time
        var now = DateTime.Now;
        var diff = now - timestamp;
        string timeAgo;

        if (diff.TotalSeconds < 60)
            timeAgo = $"{(int)diff.TotalSeconds}s";
        else if (diff.TotalMinutes < 60)
            timeAgo = $"{(int)diff.TotalMinutes}m {(int)diff.Seconds % 60}s";
        else if (diff.TotalHours < 24)
            timeAgo = $"{(int)diff.TotalHours}h {(int)diff.Minutes % 60}m";
        else if (diff.TotalDays < 30)
            timeAgo = $"{(int)diff.TotalDays}d {(int)diff.Hours % 24}h";
        else if (diff.TotalDays < 365)
            timeAgo = $"{(int)(diff.TotalDays / 30)}mo {(int)diff.TotalDays % 30}d";
        else
            timeAgo = $"{(int)(diff.TotalDays / 365)}y {(int)(diff.TotalDays % 365 / 30)}mo";
        return timeAgo;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (null == value || value is not DateTime timestamp)
            return string.Empty;

        var timeSince = GetTimeSinceString(timestamp);
        return $"{timestamp:MM/dd/yyyy h:mm tt} ({timeSince} ago)";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string str)
            return Avalonia.Data.BindingOperations.DoNothing;

        // Extract just the timestamp part (before the first open parenthesis)
        var match = Regex.Match(str, @"^(.*?)\s+\(");
        var datePart = match.Success ? match.Groups[1].Value.Trim() : str;

        if (DateTime.TryParse(datePart, culture, DateTimeStyles.AssumeLocal, out var result))
            return result;

        return Avalonia.Data.BindingOperations.DoNothing;
    }
}

/// <summary>
/// Converts a millisecond duration into the same compact human-readable format used elsewhere in the app.
/// </summary>
public sealed class DurationMillisToStringConverter : IValueConverter
{
    public static readonly DurationMillisToStringConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            long ms => ms.MillisToString(),
            int ms => ((long)ms).MillisToString(),
            TimeSpan duration => ((long)duration.TotalMilliseconds).MillisToString(),
            _ => string.Empty
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Avalonia.Data.BindingOperations.DoNothing;
    }
}

/// <summary>
/// Converts a duration and an external refresh tick to display text.
/// The tick value is ignored but forces the binding to re-evaluate.
/// </summary>
public sealed class DurationWithRefreshConverter : IMultiValueConverter
{
    public static readonly DurationWithRefreshConverter Instance = new();

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count == 0)
        {
            return string.Empty;
        }

        return values[0] switch
        {
            long ms => ms.MillisToString(),
            int ms => ((long)ms).MillisToString(),
            TimeSpan duration => ((long)duration.TotalMilliseconds).MillisToString(),
            _ => string.Empty
        };
    }
}
