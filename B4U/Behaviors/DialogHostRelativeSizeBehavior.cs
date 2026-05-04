using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;

namespace B4U.Behaviors;

/// <summary>
/// Applies an initial dialog content size as a ratio of the current screen working area.
/// The sizing is applied once when the view is attached to the visual tree.
/// </summary>
public sealed class DialogHostRelativeSizeBehavior : Behavior<Control>
{
    public static readonly StyledProperty<double> WidthRatioProperty =
        AvaloniaProperty.Register<DialogHostRelativeSizeBehavior, double>(nameof(WidthRatio), 0);

    public static readonly StyledProperty<double> HeightRatioProperty =
        AvaloniaProperty.Register<DialogHostRelativeSizeBehavior, double>(nameof(HeightRatio), 0);

    public static readonly StyledProperty<double> MinWidthProperty =
        AvaloniaProperty.Register<DialogHostRelativeSizeBehavior, double>(nameof(MinWidth), 0);

    public static readonly StyledProperty<double> MinHeightProperty =
        AvaloniaProperty.Register<DialogHostRelativeSizeBehavior, double>(nameof(MinHeight), 0);

    private bool _hasApplied;

    /// <summary>
    /// Gets or sets the initial width ratio (0-1) of the current screen working area.
    /// </summary>
    public double WidthRatio
    {
        get => GetValue(WidthRatioProperty);
        set => SetValue(WidthRatioProperty, value);
    }

    /// <summary>
    /// Gets or sets the initial height ratio (0-1) of the current screen working area.
    /// </summary>
    public double HeightRatio
    {
        get => GetValue(HeightRatioProperty);
        set => SetValue(HeightRatioProperty, value);
    }

    /// <summary>
    /// Gets or sets the minimum width applied after ratio sizing.
    /// </summary>
    public double MinWidth
    {
        get => GetValue(MinWidthProperty);
        set => SetValue(MinWidthProperty, value);
    }

    /// <summary>
    /// Gets or sets the minimum height applied after ratio sizing.
    /// </summary>
    public double MinHeight
    {
        get => GetValue(MinHeightProperty);
        set => SetValue(MinHeightProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject is null)
        {
            return;
        }

        AssociatedObject.AttachedToVisualTree += OnAttachedToVisualTree;
        TryApplyInitialSize();
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.AttachedToVisualTree -= OnAttachedToVisualTree;
        }

        base.OnDetaching();
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        TryApplyInitialSize();
    }

    private void TryApplyInitialSize()
    {
        if (_hasApplied || AssociatedObject is null)
        {
            return;
        }

        if (TopLevel.GetTopLevel(AssociatedObject) is not Window window)
        {
            return;
        }

        Size referenceSize = GetScreenWorkingAreaSize(window);
        if (referenceSize.Width <= 0 || referenceSize.Height <= 0)
        {
            referenceSize = window.ClientSize;
        }

        if (referenceSize.Width <= 0 || referenceSize.Height <= 0)
        {
            referenceSize = window.Bounds.Size;
        }

        if (referenceSize.Width <= 0 || referenceSize.Height <= 0)
        {
            return;
        }

        if (WidthRatio > 0)
        {
            double width = Math.Max(MinWidth, referenceSize.Width * WidthRatio);
            if (!double.IsNaN(AssociatedObject.MaxWidth) && AssociatedObject.MaxWidth > 0)
            {
                width = Math.Min(width, AssociatedObject.MaxWidth);
            }

            AssociatedObject.Width = width;
        }

        if (HeightRatio > 0)
        {
            double height = Math.Max(MinHeight, referenceSize.Height * HeightRatio);
            if (!double.IsNaN(AssociatedObject.MaxHeight) && AssociatedObject.MaxHeight > 0)
            {
                height = Math.Min(height, AssociatedObject.MaxHeight);
            }

            AssociatedObject.Height = height;
        }

        _hasApplied = true;
    }

    private static Size GetScreenWorkingAreaSize(Window window)
    {
        Screens? screens = window.Screens;
        if (screens is null)
        {
            return default;
        }

        Avalonia.Platform.Screen? screen =
            screens.ScreenFromWindow(window)
            ?? screens.ScreenFromTopLevel(window)
            ?? screens.Primary;
        if (screen is null)
        {
            return default;
        }

        double scale = screen.Scaling > 0 ? screen.Scaling : 1.0;
        double width = screen.WorkingArea.Width / scale;
        double height = screen.WorkingArea.Height / scale;
        return new Size(width, height);
    }
}
