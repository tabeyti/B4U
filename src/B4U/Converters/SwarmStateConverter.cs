using System;
using System.Globalization;
using Avalonia.Data.Converters;
using B4U.Models.Swarm;

namespace B4U.Converters;

/// <summary>
/// Converter for Swarm review state checks
/// </summary>
public class SwarmStateConverter : IValueConverter
{
    public static readonly SwarmStateConverter IsNeedsReview = new() { TargetState = SwarmReviewState.NeedsReview };
    public static readonly SwarmStateConverter IsApproved = new() { TargetState = SwarmReviewState.Approved };
    public static readonly SwarmStateConverter IsNeedsRevision = new() { TargetState = SwarmReviewState.NeedsRevision };
    public static readonly SwarmStateConverter IsRejected = new() { TargetState = SwarmReviewState.Rejected };
    public static readonly SwarmStateConverter IsDraft = new() { TargetState = SwarmReviewState.Draft };
    public static readonly SwarmStateConverter IsArchived = new() { TargetState = SwarmReviewState.Archived };
    
    public SwarmReviewState TargetState { get; set; }
    
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is SwarmReviewState state)
        {
            return state == TargetState;
        }
        return false;
    }
    
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
