using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using B4U.Configuration;
using ReactiveUI;
using SkiaSharp;
using Splat;
using System;
using System.Diagnostics;

namespace B4U.Controls;

/// <summary>
/// Renders the animated Flow Canvas top-bar background using a Skia runtime shader.
/// </summary>
public sealed class FlowCanvasBackground : Control
{
    private const string BackgroundColorKey = "AppBrush.Surface.AppPrimary";
    private const string LowColorKey = "AppBrush.Surface.AppPrimary.Palette0";
    private const string MidColorKey = "AppBrush.Surface.AppPrimary.Palette2";
    private const string HighColorKey = "AppBrush.Surface.AppPrimary.Palette4";
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer;
    private readonly SKRuntimeEffect _effect;
    private Window? _animationWindow;
    private IDisposable? _settingsSubscription;
    private ThemeVariant? _lastThemeVariant;
    private bool _isAttached;
    private bool _isApplicationActive = true;
    private TopBarAnimationPattern _pattern = TopBarAnimationSettings.DefaultPattern;
    private float _speed = (float)TopBarAnimationSettings.DefaultFlowCanvasSpeed;
    private int _raySteps = TopBarAnimationSettings.DefaultFlowCanvasRaySteps;
    private int _turbulenceSteps = TopBarAnimationSettings.DefaultFlowCanvasTurbulenceSteps;
    private float _turbulenceStrength = (float)TopBarAnimationSettings.DefaultFlowCanvasTurbulenceStrength;
    private float _brightness = (float)TopBarAnimationSettings.DefaultFlowCanvasBrightness;
    private float _bandHeight = (float)TopBarAnimationSettings.DefaultFlowCanvasBandHeight;
    private float _bandSoftness = (float)TopBarAnimationSettings.DefaultFlowCanvasBandSoftness;
    private float _horizontalDetail = (float)TopBarAnimationSettings.DefaultFlowCanvasHorizontalDetail;
    private float[] _backgroundColor = [22f / 255f, 22f / 255f, 26f / 255f];
    private float[] _lowColor = [72f / 255f, 40f / 255f, 112f / 255f];
    private float[] _midColor = [122f / 255f, 63f / 255f, 180f / 255f];
    private float[] _highColor = [178f / 255f, 106f / 255f, 232f / 255f];

    private const string Sksl = @"uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_low_color;
uniform vec3 u_mid_color;
uniform vec3 u_high_color;
uniform float u_speed;
uniform float u_ray_steps;
uniform float u_turbulence_steps;
uniform float u_turbulence_strength;
uniform float u_brightness;
uniform float u_band_height;
uniform float u_band_softness;
uniform float u_horizontal_detail;

vec4 tanh4(vec4 x) {
    vec4 e2 = exp(2.0 * x);
    return (e2 - 1.0) / (e2 + 1.0);
}

vec4 main(vec2 fragCoord) {
    // Map the entire wide bar into the rotated square flow domain. Without
    // this aspect correction, only a header-height slice appears at center.
    float domainSize = u_resolution.y;
    vec2 point = vec2(
        fragCoord.y,
        (u_resolution.x - fragCoord.x) * domainSize / max(u_resolution.x, 1.0)
            * u_horizontal_detail);
    vec2 rotatedResolution = vec2(domainSize);
    float time = u_time * u_speed;
    vec4 field = vec4(0.0);
    float depth = 0.0;
    float distanceToField = 0.0;

    for (int ray = 0; ray < 32; ++ray) {
        if (float(ray) >= u_ray_steps) break;
        float rayIndex = float(ray) + 1.0;
        vec3 p = depth * normalize(vec3(point + point, 0.0) - rotatedResolution.xyx) + 0.1;
        p.z += 9.0;
        p = vec3(atan(p.z, p.x + 0.1) * 2.0, 0.6 * p.y + time + time, length(p.xz) - 3.0);

        for (int turbulence = 0; turbulence < 10; ++turbulence) {
            if (float(turbulence) >= u_turbulence_steps) break;
            distanceToField = float(turbulence) + 1.0;
            p += sin(p.yzx * distanceToField + time + 0.5 * rayIndex)
                / distanceToField * u_turbulence_strength;
        }

        depth += distanceToField = 0.4 * length(vec4(0.3 * cos(p) - 0.3, p.z));
        field += (1.0 + cos(p.y + rayIndex * 0.4 + vec4(6.0, 1.0, 2.0, 0.0)))
            / max(distanceToField, 0.0001);
    }

    field = tanh4(field * field / 6000.0) * u_brightness;
    vec3 channelWeights = clamp(field.rgb, 0.0, 1.0);
    float luminance = max(max(channelWeights.r, channelWeights.g), channelWeights.b);
    float weightTotal = max(channelWeights.r + channelWeights.g + channelWeights.b, 0.0001);
    vec3 flowColor = (u_low_color * channelWeights.r
        + u_mid_color * channelWeights.g
        + u_high_color * channelWeights.b) / weightTotal;
    // Retain the source shader's independently phased RGB detail instead of
    // reducing the whole field to a single monochrome intensity.
    flowColor *= 0.72 + channelWeights * 0.55;
    float centerDistance = abs(fragCoord.y / u_resolution.y - 0.5);
    float band = 1.0 - smoothstep(u_band_height * 0.5,
        u_band_height * 0.5 + u_band_softness, centerDistance);
    vec3 color = mix(u_background_color, flowColor, clamp(luminance * band, 0.0, 1.0));
    return vec4(color, 1.0);
}";

    /// <summary>Initializes a new instance of the <see cref="FlowCanvasBackground"/> class.</summary>
    public FlowCanvasBackground()
    {
        _effect = SKRuntimeEffect.CreateShader(Sksl, out string? errors)
            ?? throw new InvalidOperationException($"SkSL compile error: {errors}");
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) => InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        SubscribeToWindowActivity();
        SubscribeToSettings();
        UpdateAnimationState();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _isAttached = false;
        UnsubscribeFromWindowActivity();
        StopAnimation();
        _settingsSubscription?.Dispose();
        _settingsSubscription = null;
    }

    public override void Render(DrawingContext context)
    {
        if (_pattern != TopBarAnimationPattern.FlowCanvas) return;
        UpdateThemeColorsIfNeeded();
        context.Custom(new FlowCanvasOp(new Rect(Bounds.Size), _effect,
            (float)_clock.Elapsed.TotalSeconds, _backgroundColor, _lowColor, _midColor, _highColor, _speed,
            _raySteps, _turbulenceSteps, _turbulenceStrength, _brightness, _bandHeight, _bandSoftness,
            _horizontalDetail));
    }

    private void SubscribeToSettings()
    {
        if (_settingsSubscription != null) return;
        TopBarAnimationSettings? settings = Locator.Current.GetService<UserSettings>()?.TopBarAnimation;
        if (settings == null) return;
        ApplySettings(settings);
        _settingsSubscription = settings.Changed.Subscribe(_ =>
        {
            ApplySettings(settings);
            UpdateAnimationState();
            InvalidateVisual();
        });
    }

    private void ApplySettings(TopBarAnimationSettings settings)
    {
        _pattern = settings.Pattern;
        _speed = (float)Math.Clamp(settings.FlowCanvasSpeed, TopBarAnimationSettings.MinFlowCanvasSpeed, TopBarAnimationSettings.MaxFlowCanvasSpeed);
        _raySteps = Math.Clamp(settings.FlowCanvasRaySteps, TopBarAnimationSettings.MinFlowCanvasRaySteps, TopBarAnimationSettings.MaxFlowCanvasRaySteps);
        _turbulenceSteps = Math.Clamp(settings.FlowCanvasTurbulenceSteps, TopBarAnimationSettings.MinFlowCanvasTurbulenceSteps, TopBarAnimationSettings.MaxFlowCanvasTurbulenceSteps);
        _turbulenceStrength = (float)Math.Clamp(settings.FlowCanvasTurbulenceStrength, TopBarAnimationSettings.MinFlowCanvasTurbulenceStrength, TopBarAnimationSettings.MaxFlowCanvasTurbulenceStrength);
        _brightness = (float)Math.Clamp(settings.FlowCanvasBrightness, TopBarAnimationSettings.MinFlowCanvasBrightness, TopBarAnimationSettings.MaxFlowCanvasBrightness);
        _bandHeight = (float)Math.Clamp(settings.FlowCanvasBandHeight, TopBarAnimationSettings.MinFlowCanvasBandHeight, TopBarAnimationSettings.MaxFlowCanvasBandHeight);
        _bandSoftness = (float)Math.Clamp(settings.FlowCanvasBandSoftness, TopBarAnimationSettings.MinFlowCanvasBandSoftness, TopBarAnimationSettings.MaxFlowCanvasBandSoftness);
        _horizontalDetail = (float)Math.Clamp(settings.FlowCanvasHorizontalDetail, TopBarAnimationSettings.MinFlowCanvasHorizontalDetail, TopBarAnimationSettings.MaxFlowCanvasHorizontalDetail);
    }

    private void SubscribeToWindowActivity()
    {
        if (TopLevel.GetTopLevel(this) is not Window window || ReferenceEquals(window, _animationWindow)) return;
        UnsubscribeFromWindowActivity();
        _animationWindow = window;
        _isApplicationActive = ApplicationWindowActivity.HasActiveWindow(window);
        window.Activated += OnWindowActivated;
        window.Deactivated += OnWindowDeactivated;
    }

    private void UnsubscribeFromWindowActivity()
    {
        if (_animationWindow != null)
        {
            _animationWindow.Activated -= OnWindowActivated;
            _animationWindow.Deactivated -= OnWindowDeactivated;
            _animationWindow = null;
        }
        _isApplicationActive = true;
    }

    private void OnWindowActivated(object? sender, EventArgs e)
    {
        _isApplicationActive = true;
        UpdateAnimationState();
        InvalidateVisual();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (_animationWindow == null) return;
        _isApplicationActive = ApplicationWindowActivity.HasActiveWindow(_animationWindow);
        UpdateAnimationState();
    });

    private void UpdateAnimationState()
    {
        if (_isAttached && _isApplicationActive && _pattern == TopBarAnimationPattern.FlowCanvas)
        {
            if (!_clock.IsRunning) _clock.Start();
            if (!_timer.IsEnabled) _timer.Start();
        }
        else StopAnimation();
    }

    private void StopAnimation()
    {
        if (_timer.IsEnabled) _timer.Stop();
        if (_clock.IsRunning) _clock.Stop();
    }

    private void UpdateThemeColorsIfNeeded()
    {
        ThemeVariant? theme = ActualThemeVariant;
        if (Equals(theme, _lastThemeVariant)) return;
        _lastThemeVariant = theme;
        _backgroundColor = ToUniform(ResolveColor(BackgroundColorKey, Color.FromRgb(22, 22, 26)));
        _lowColor = ToUniform(ResolveColor(LowColorKey, Color.FromRgb(72, 40, 112)));
        _midColor = ToUniform(ResolveColor(MidColorKey, Color.FromRgb(122, 63, 180)));
        _highColor = ToUniform(ResolveColor(HighColorKey, Color.FromRgb(178, 106, 232)));
    }

    private Color ResolveColor(string key, Color fallback)
    {
        if (!this.TryFindResource(key, ActualThemeVariant, out object? value)) return fallback;
        return value is Color color ? color : value is ISolidColorBrush brush ? brush.Color : fallback;
    }

    private static float[] ToUniform(Color color) => [color.R / 255f, color.G / 255f, color.B / 255f];

    private sealed class FlowCanvasOp(Rect rect, SKRuntimeEffect effect, float time, float[] backgroundColor,
        float[] lowColor, float[] midColor, float[] highColor, float speed,
        int raySteps, int turbulenceSteps, float turbulenceStrength,
        float brightness, float bandHeight, float bandSoftness, float horizontalDetail) : ICustomDrawOperation
    {
        public Rect Bounds => rect;
        public void Dispose() { }
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public bool HitTest(Point p) => false;
        public void Render(ImmediateDrawingContext context)
        {
            ISkiaSharpApiLeaseFeature? feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature == null || rect.Width <= 0 || rect.Height <= 0) return;
            using var lease = feature.Lease();
            SKCanvas canvas = lease.SkCanvas;
            canvas.Save();
            canvas.Translate((float)rect.X, (float)rect.Y);
            var uniforms = new SKRuntimeEffectUniforms(effect);
            uniforms["u_resolution"] = new[] { (float)rect.Width, (float)rect.Height };
            uniforms["u_time"] = time;
            uniforms["u_background_color"] = backgroundColor;
            uniforms["u_low_color"] = lowColor;
            uniforms["u_mid_color"] = midColor;
            uniforms["u_high_color"] = highColor;
            uniforms["u_speed"] = speed;
            uniforms["u_ray_steps"] = (float)raySteps;
            uniforms["u_turbulence_steps"] = (float)turbulenceSteps;
            uniforms["u_turbulence_strength"] = turbulenceStrength;
            uniforms["u_brightness"] = brightness;
            uniforms["u_band_height"] = bandHeight;
            uniforms["u_band_softness"] = bandSoftness;
            uniforms["u_horizontal_detail"] = horizontalDetail;
            using SKShader shader = effect.ToShader(uniforms);
            using var paint = new SKPaint { Shader = shader };
            canvas.DrawRect(0, 0, (float)rect.Width, (float)rect.Height, paint);
            canvas.Restore();
        }
    }
}
