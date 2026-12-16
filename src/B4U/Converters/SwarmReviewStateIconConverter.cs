using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using B4U.Models.Swarm;

namespace B4U.Converters;

/// <summary>
/// Converts Swarm review state to icon glyph name.
/// Pass converter parameter "isVisible" to return visibility instead.
/// </summary>
public sealed class SwarmReviewStateIconConverter : IValueConverter
{
    public static readonly SwarmReviewStateIconConverter Instance = new();

    private const string IsVisibleParameter = "isVisible";

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SwarmReviewState state)
        {
            return parameter is string mode && string.Equals(mode, IsVisibleParameter, StringComparison.OrdinalIgnoreCase)
                ? false
                : ResolveIconResourceKey("AppIcon.Dialog.Confirmation");
        }

        if (parameter is string visibilityMode &&
            string.Equals(visibilityMode, IsVisibleParameter, StringComparison.OrdinalIgnoreCase))
        {
            return state != SwarmReviewState.None;
        }

        return ResolveIconResourceKey(state switch
        {
            SwarmReviewState.NeedsReview => "AppIcon.Entity.Review",
            SwarmReviewState.Approved => "AppIcon.Status.Approved",
            SwarmReviewState.NeedsRevision => "AppIcon.Status.NeedsRevision",
            SwarmReviewState.Rejected => "AppIcon.Status.Rejected",
            SwarmReviewState.Draft => "AppIcon.Status.Draft",
            SwarmReviewState.Archived => "AppIcon.Status.Archived",
            SwarmReviewState.Dead => "AppIcon.Status.Dead",
            SwarmReviewState.None => "AppIcon.Dialog.Confirmation",
            _ => "AppIcon.Dialog.Confirmation"
        });
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }

    private static string ResolveIconResourceKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return key;
        }

        Application? app = Application.Current;
        if (app is null)
        {
            return key;
        }

        if (app.TryGetResource(key, app.ActualThemeVariant, out object? resource)
            && resource is string iconValue
            && !string.IsNullOrWhiteSpace(iconValue))
        {
            return iconValue;
        }

        return key;
    }
}
