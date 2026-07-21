using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace B4U.UI.Controls;

/// <summary>
/// Renders one shared animated hover outline for toolbar item containers.
/// </summary>
public sealed class CustomizeableToolBarHoverIndicator : Border
{
    private readonly TranslateTransform _translation;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>
    /// Defines the <see cref="AnimationDuration"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<CustomizeableToolBarHoverIndicator, TimeSpan>(
            nameof(AnimationDuration),
            TimeSpan.FromMilliseconds(140));

    /// <summary>
    /// Gets or sets the duration used to fade the shared indicator.
    /// </summary>
    public TimeSpan AnimationDuration
    {
        get => GetValue(AnimationDurationProperty);
        set => SetValue(AnimationDurationProperty, value);
    }

    static CustomizeableToolBarHoverIndicator()
    {
        AnimationDurationProperty.Changed.AddClassHandler<CustomizeableToolBarHoverIndicator, TimeSpan>(
            static (indicator, _) => indicator.UpdateTransitions());
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomizeableToolBarHoverIndicator"/> class.
    /// </summary>
    public CustomizeableToolBarHoverIndicator()
    {
        IsHitTestVisible = false;
        Opacity = 0;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        _translation = new TranslateTransform();
        RenderTransform = _translation;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += OnAnimationTick;
        UpdateTransitions();
    }

    internal void MoveTo(Rect bounds)
    {
        SetBounds(bounds);
        Opacity = 1;
        StartBrushAnimation();
    }

    internal void ShowImmediately(Rect bounds)
    {
        SetBounds(bounds);
        Transitions? transitions = Transitions;
        Transitions = null;
        Opacity = 1;
        Transitions = transitions;
        StartBrushAnimation();
    }

    internal void Hide()
    {
        Opacity = 0;
        _timer.Stop();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        UpdateBrush();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateTransitions()
    {
        Transitions =
        [
            new DoubleTransition
            {
                Property = OpacityProperty,
                Duration = AnimationDuration
            }
        ];
    }

    private void SetBounds(Rect bounds)
    {
        Width = bounds.Width;
        Height = bounds.Height;
        _translation.X = bounds.X;
        _translation.Y = bounds.Y;
    }

    private void StartBrushAnimation()
    {
        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (BorderBrush is ConicGradientBrush brush)
        {
            brush.Angle = _clock.Elapsed.TotalSeconds * 180 % 360;
        }
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e) => UpdateBrush();

    private void UpdateBrush()
    {
        Color accent = ResolveColor("AppBrush.Accent.Primary", Color.FromRgb(42, 157, 255));
        Color accentLight = ResolveColor("AppBrush.Accent.PrimaryLight", Color.FromRgb(118, 204, 255));
        Color baseColor = Color.FromArgb(82, accent.R, accent.G, accent.B);
        Color shoulder = Color.FromArgb(190, accentLight.R, accentLight.G, accentLight.B);
        Color highlight = Color.FromArgb(255, 245, 252, 255);

        BorderBrush = new ConicGradientBrush
        {
            Center = RelativePoint.Center,
            GradientStops =
            {
                new GradientStop(baseColor, 0),
                new GradientStop(baseColor, 0.72),
                new GradientStop(shoulder, 0.81),
                new GradientStop(highlight, 0.87),
                new GradientStop(shoulder, 0.93),
                new GradientStop(baseColor, 1)
            }
        };
    }

    private Color ResolveColor(string key, Color fallback)
    {
        if (!this.TryFindResource(key, ActualThemeVariant, out object? resource))
        {
            return fallback;
        }

        return resource switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => fallback
        };
    }
}
