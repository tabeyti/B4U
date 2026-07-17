using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace B4U.UI.Controls;

/// <summary>
/// Animates the shared expanded toolbar surface without changing shell layout measurements.
/// </summary>
[PseudoClasses(ExpandedPseudoClass)]
public sealed class CustomizeableToolBarExpansionHost : ContentControl
{
    internal const string ExpandedPseudoClass = ":expanded";

    /// <summary>
    /// Defines the <see cref="IsExpanded"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<CustomizeableToolBarExpansionHost, bool>(nameof(IsExpanded));

    /// <summary>
    /// Defines the <see cref="AnimationDuration"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<CustomizeableToolBarExpansionHost, TimeSpan>(
            nameof(AnimationDuration),
            TimeSpan.FromMilliseconds(160));

    /// <summary>
    /// Defines the <see cref="CollapsedExtent"/> property.
    /// </summary>
    public static readonly StyledProperty<double> CollapsedExtentProperty =
        AvaloniaProperty.Register<CustomizeableToolBarExpansionHost, double>(nameof(CollapsedExtent), 72);

    /// <summary>
    /// Defines the <see cref="ExpandedExtent"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ExpandedExtentProperty =
        AvaloniaProperty.Register<CustomizeableToolBarExpansionHost, double>(nameof(ExpandedExtent), 320);

    /// <summary>
    /// Gets or sets whether the detail surface is revealed.
    /// </summary>
    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    /// <summary>
    /// Gets or sets the reveal transition duration. Use zero to disable motion.
    /// </summary>
    public TimeSpan AnimationDuration
    {
        get => GetValue(AnimationDurationProperty);
        set => SetValue(AnimationDurationProperty, value);
    }

    /// <summary>
    /// Gets or sets the width matching the compact toolbar rail.
    /// </summary>
    public double CollapsedExtent
    {
        get => GetValue(CollapsedExtentProperty);
        set => SetValue(CollapsedExtentProperty, value);
    }

    /// <summary>
    /// Gets or sets the width of the revealed toolbar rail.
    /// </summary>
    public double ExpandedExtent
    {
        get => GetValue(ExpandedExtentProperty);
        set => SetValue(ExpandedExtentProperty, value);
    }

    static CustomizeableToolBarExpansionHost()
    {
        IsExpandedProperty.Changed.AddClassHandler<CustomizeableToolBarExpansionHost, bool>(
            static (host, _) => host.UpdateExpansionVisual());
        AnimationDurationProperty.Changed.AddClassHandler<CustomizeableToolBarExpansionHost, TimeSpan>(
            static (host, _) => host.UpdateTransitions());
        CollapsedExtentProperty.Changed.AddClassHandler<CustomizeableToolBarExpansionHost, double>(
            static (host, _) => host.UpdateExpansionVisual());
        ExpandedExtentProperty.Changed.AddClassHandler<CustomizeableToolBarExpansionHost, double>(
            static (host, _) => host.UpdateExpansionVisual());
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomizeableToolBarExpansionHost"/> class.
    /// </summary>
    public CustomizeableToolBarExpansionHost()
    {
        ClipToBounds = true;
        UpdateTransitions();
        UpdateExpansionVisual();
    }

    private void UpdateTransitions()
    {
        Transitions =
        [
            new DoubleTransition
            {
                Property = WidthProperty,
                Duration = AnimationDuration
            },
            new DoubleTransition
            {
                Property = OpacityProperty,
                Duration = AnimationDuration
            }
        ];
    }

    private void UpdateExpansionVisual()
    {
        PseudoClasses.Set(ExpandedPseudoClass, IsExpanded);
        Opacity = IsExpanded ? 1 : 0;
        Width = IsExpanded ? ExpandedExtent : CollapsedExtent;
    }
}
