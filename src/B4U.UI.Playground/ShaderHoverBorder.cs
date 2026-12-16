using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;

namespace B4U.UI.Playground;

/// <summary>
/// Experimental decorator that renders an animated SkSL border while its visual subtree is hovered.
/// </summary>
public sealed class ShaderHoverBorder : Decorator
{
    private const string ShaderSource = """
        uniform float2 u_resolution;
        uniform float u_time;
        uniform float u_hover;
        uniform float u_radius;
        uniform float u_thickness;
        uniform float3 u_color_a;
        uniform float3 u_color_b;

        float roundedBox(float2 point, float2 halfSize, float radius)
        {
            float2 q = abs(point) - halfSize + radius;
            return length(max(q, float2(0.0))) + min(max(q.x, q.y), 0.0) - radius;
        }

        half4 main(float2 fragCoord)
        {
            float2 center = u_resolution * 0.5;
            float2 point = fragCoord - center;
            float radius = min(u_radius, min(center.x, center.y) - 1.0);
            float distance = roundedBox(point, center - 1.0, radius);

            float outer = 1.0 - smoothstep(-0.25, 0.85, distance);
            float inner = 1.0 - smoothstep(-u_thickness - 0.85, -u_thickness + 0.25, distance);
            float border = max(outer - inner, 0.0);

            float angle = atan(point.y, point.x) / 6.2831853 + 0.5;
            float travel = fract(angle - u_time * 0.32);
            float comet = pow(max(0.0, 1.0 - abs(travel - 0.5) * 2.0), 9.0);
            float counterTravel = fract(angle + u_time * 0.19 + 0.37);
            float counterComet = pow(max(0.0, 1.0 - abs(counterTravel - 0.5) * 2.0), 14.0);
            float electric = 0.52 + 0.48 * sin(fragCoord.x * 0.16 - fragCoord.y * 0.11 + u_time * 7.0);

            float energy = clamp(0.24 + comet * 1.4 + counterComet * 0.9 + electric * 0.22, 0.0, 1.8);
            float3 color = mix(u_color_a, u_color_b, clamp(comet + electric * 0.3, 0.0, 1.0));
            color *= energy;
            float alpha = border * u_hover * clamp(0.5 + energy, 0.0, 1.0);
            return half4(color * alpha, alpha);
        }
        """;

    private static readonly SKRuntimeEffect RuntimeEffect =
        SKRuntimeEffect.CreateShader(ShaderSource, out string? errors)
        ?? throw new InvalidOperationException($"Shader hover-border compilation failed: {errors}");

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Stopwatch _frameClock = new();
    private float _hoverProgress;
    private bool _isAttached;
    private float[] _colorA = [0.15f, 0.62f, 1.0f];
    private float[] _colorB = [0.76f, 0.30f, 1.0f];

    /// <summary>
    /// Defines the <see cref="Radius"/> property.
    /// </summary>
    public static readonly StyledProperty<double> RadiusProperty =
        AvaloniaProperty.Register<ShaderHoverBorder, double>(nameof(Radius), 10);

    /// <summary>
    /// Defines the <see cref="ShaderThickness"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ShaderThicknessProperty =
        AvaloniaProperty.Register<ShaderHoverBorder, double>(nameof(ShaderThickness), 3);

    /// <summary>
    /// Gets or sets the shader border radius in logical pixels.
    /// </summary>
    public double Radius
    {
        get => GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    /// <summary>
    /// Gets or sets the shader border thickness in logical pixels.
    /// </summary>
    public double ShaderThickness
    {
        get => GetValue(ShaderThicknessProperty);
        set => SetValue(ShaderThicknessProperty, value);
    }

    static ShaderHoverBorder()
    {
        IsPointerOverProperty.Changed.AddClassHandler<ShaderHoverBorder, bool>(
            static (border, args) => border.OnPointerOverChanged(args.NewValue.Value));
        AffectsRender<ShaderHoverBorder>(RadiusProperty, ShaderThicknessProperty);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ShaderHoverBorder"/> class.
    /// </summary>
    public ShaderHoverBorder()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += OnAnimationTick;
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_hoverProgress <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        context.Custom(new ShaderBorderOperation(
            new Rect(Bounds.Size),
            (float)_clock.Elapsed.TotalSeconds,
            _hoverProgress,
            (float)Radius,
            (float)ShaderThickness,
            _colorA,
            _colorB));
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        UpdatePalette();
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        UpdateAnimationState();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        _timer.Stop();
        _frameClock.Reset();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnPointerOverChanged(bool isPointerOver)
    {
        UpdateAnimationState();
        if (!isPointerOver && _hoverProgress <= 0)
        {
            InvalidateVisual();
        }
    }

    private void UpdateAnimationState()
    {
        if (!_isAttached || (!IsPointerOver && _hoverProgress <= 0))
        {
            _timer.Stop();
            _frameClock.Reset();
            return;
        }

        if (!_timer.IsEnabled)
        {
            _frameClock.Restart();
            _timer.Start();
        }
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        double elapsedSeconds = _frameClock.Elapsed.TotalSeconds;
        _frameClock.Restart();
        float target = IsPointerOver ? 1 : 0;
        float step = (float)(elapsedSeconds / 0.16);
        _hoverProgress = MoveTowards(_hoverProgress, target, step);
        InvalidateVisual();
        UpdateAnimationState();
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        UpdatePalette();
        InvalidateVisual();
    }

    private void UpdatePalette()
    {
        _colorA = ResolveColor("AppBrush.Accent.Primary", Color.FromRgb(38, 158, 255));
        _colorB = ResolveColor("AppBrush.Accent.Secondary", Color.FromRgb(194, 76, 255));
    }

    private float[] ResolveColor(string key, Color fallback)
    {
        if (!this.TryFindResource(key, ActualThemeVariant, out object? resource))
        {
            return ToUniform(fallback);
        }

        Color color = resource switch
        {
            Color value => value,
            ISolidColorBrush brush => brush.Color,
            _ => fallback
        };
        return ToUniform(color);
    }

    private static float MoveTowards(float current, float target, float maximumDelta)
    {
        if (Math.Abs(target - current) <= maximumDelta)
        {
            return target;
        }

        return current + Math.Sign(target - current) * maximumDelta;
    }

    private static float[] ToUniform(Color color) =>
        [color.R / 255f, color.G / 255f, color.B / 255f];

    private sealed class ShaderBorderOperation(
        Rect bounds,
        float time,
        float hover,
        float radius,
        float thickness,
        float[] colorA,
        float[] colorB) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public void Dispose()
        {
        }

        public bool Equals(ICustomDrawOperation? other) => false;

        public bool HitTest(Point p) => false;

        public void Render(ImmediateDrawingContext context)
        {
            ISkiaSharpApiLeaseFeature? feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature is null)
            {
                return;
            }

            using ISkiaSharpApiLease lease = feature.Lease();
            using SKRuntimeEffectUniforms uniforms = new(RuntimeEffect)
            {
                ["u_resolution"] = new[] { (float)bounds.Width, (float)bounds.Height },
                ["u_time"] = time,
                ["u_hover"] = hover,
                ["u_radius"] = radius,
                ["u_thickness"] = thickness,
                ["u_color_a"] = colorA,
                ["u_color_b"] = colorB
            };
            using SKShader shader = RuntimeEffect.ToShader(uniforms);
            using SKPaint paint = new() { Shader = shader, IsAntialias = true };
            lease.SkCanvas.DrawRect(0, 0, (float)bounds.Width, (float)bounds.Height, paint);
        }
    }
}
