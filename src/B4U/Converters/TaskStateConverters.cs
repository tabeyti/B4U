using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using B4U.Common;
using B4U.Models.CodeReview;

namespace B4U.Converters;

/// <summary>
/// Converts a <see cref="CommentTaskState"/> to a color brush for task state badges.
/// Open = orange/red, Addressed = blue, Verified = green.
/// </summary>
public sealed class TaskStateBrushConverter : IValueConverter
{
    public static TaskStateBrushConverter Instance { get; } = new();

    private static readonly SolidColorBrush OpenBrush = new(Color.Parse("#F57C00"));
    private static readonly SolidColorBrush AddressedBrush = new(Color.Parse("#1976D2"));
    private static readonly SolidColorBrush VerifiedBrush = new(Color.Parse("#388E3C"));
    private static readonly SolidColorBrush CommentBrush = new(Color.Parse("#757575"));

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is CommentTaskState state)
        {
            return state switch
            {
                CommentTaskState.Open => OpenBrush,
                CommentTaskState.Addressed => AddressedBrush,
                CommentTaskState.Verified => VerifiedBrush,
                _ => CommentBrush
            };
        }
        return CommentBrush;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// Converts a <see cref="CommentTaskState"/> to a bool for conditional visibility.
/// Each static instance matches a specific state.
/// </summary>
public sealed class TaskStateVisibilityConverter : IValueConverter
{
    private readonly CommentTaskState _targetState;

    public static TaskStateVisibilityConverter IsOpen { get; } = new(CommentTaskState.Open);
    public static TaskStateVisibilityConverter IsAddressed { get; } = new(CommentTaskState.Addressed);
    public static TaskStateVisibilityConverter IsVerified { get; } = new(CommentTaskState.Verified);

    private TaskStateVisibilityConverter(CommentTaskState targetState) => _targetState = targetState;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is CommentTaskState state && state == _targetState;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// Converts a <see cref="CommentTaskState"/> to an icon key for task state indicators.
/// </summary>
public sealed class TaskStateIconConverter : IValueConverter
{
    public static TaskStateIconConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is CommentTaskState state)
        {
            return state switch
            {
                CommentTaskState.Open => AppIconKeys.StatusTaskOpen,
                CommentTaskState.Addressed => AppIconKeys.StatusTaskAddressed,
                CommentTaskState.Verified => AppIconKeys.StatusTaskVerified,
                _ => AppIconKeys.EntityComment
            };
        }
        return AppIconKeys.EntityComment;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
