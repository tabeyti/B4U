using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Xaml.Interactivity;
using System;

namespace B4U.Behaviors;

/// <summary>
/// Zooms a code editor surface with Ctrl+mouse wheel by adjusting the associated control font size.
/// </summary>
public sealed class TextEditorZoomWheelBehavior : Behavior<UserControl>
{
    public static readonly StyledProperty<double> MinimumFontSizeProperty =
        AvaloniaProperty.Register<TextEditorZoomWheelBehavior, double>(nameof(MinimumFontSize), 1d);

    /// <summary>
    /// The minimum font size allowed while zooming.
    /// </summary>
    public double MinimumFontSize
    {
        get => GetValue(MinimumFontSizeProperty);
        set => SetValue(MinimumFontSizeProperty, value);
    }

    /// <summary>
    /// Calculates the next font size for a Ctrl+wheel delta.
    /// </summary>
    public static double CalculateNextFontSize(double currentFontSize, double deltaY, double minimumFontSize)
    {
        double nextFontSize = deltaY > 0 ? currentFontSize + 1d : currentFontSize - 1d;
        return Math.Max(minimumFontSize, nextFontSize);
    }

    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject is null)
        {
            return;
        }

        AssociatedObject.AddHandler(
            InputElement.PointerWheelChangedEvent,
            OnPointerWheelChanged,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.RemoveHandler(InputElement.PointerWheelChangedEvent, OnPointerWheelChanged);
        }

        base.OnDetaching();
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (AssociatedObject is null || e.KeyModifiers != KeyModifiers.Control)
        {
            return;
        }

        double currentFontSize = AssociatedObject.FontSize;
        double nextFontSize = CalculateNextFontSize(currentFontSize, e.Delta.Y, MinimumFontSize);

        if (Math.Abs(nextFontSize - currentFontSize) < double.Epsilon)
        {
            e.Handled = true;
            return;
        }

        AssociatedObject.FontSize = nextFontSize;
        e.Handled = true;
    }
}
