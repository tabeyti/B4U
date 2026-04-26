using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using B4U.Common;
using B4U.Models.Swarm;

namespace B4U.Converters;

/// <summary>
/// Converts Swarm review state to a foreground brush.
/// </summary>
public sealed class SwarmReviewStateForegroundConverter : IValueConverter
{
    public static readonly SwarmReviewStateForegroundConverter Instance = new();

    private static readonly IBrush DefaultBrush = Brushes.Transparent;

    private const string NeedsReviewBrushKey = "AppBrush.Info";
    private const string ApprovedBrushKey = "AppBrush.Success";
    private const string NeedsRevisionBrushKey = "AppBrush.Warning";
    private const string RejectedBrushKey = "AppBrush.Danger";
    private const string DraftBrushKey = "AppBrush.Text.Tertiary";
    private const string ArchivedBrushKey = "AppBrush.Text.Tertiary";
    private const string DeadBrushKey = "AppBrush.Text.Disabled";

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SwarmReviewState state)
        {
            return DefaultBrush;
        }

        return state switch
        {
            SwarmReviewState.NeedsReview => ThemeResourceResolver.ResolveBrush(NeedsReviewBrushKey, DefaultBrush),
            SwarmReviewState.Approved => ThemeResourceResolver.ResolveBrush(ApprovedBrushKey, DefaultBrush),
            SwarmReviewState.NeedsRevision => ThemeResourceResolver.ResolveBrush(NeedsRevisionBrushKey, DefaultBrush),
            SwarmReviewState.Rejected => ThemeResourceResolver.ResolveBrush(RejectedBrushKey, DefaultBrush),
            SwarmReviewState.Draft => ThemeResourceResolver.ResolveBrush(DraftBrushKey, DefaultBrush),
            SwarmReviewState.Archived => ThemeResourceResolver.ResolveBrush(ArchivedBrushKey, DefaultBrush),
            SwarmReviewState.Dead => ThemeResourceResolver.ResolveBrush(DeadBrushKey, DefaultBrush),
            _ => DefaultBrush
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
