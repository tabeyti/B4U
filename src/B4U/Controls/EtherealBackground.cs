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
/// Renders an animated ethereal top-bar background using a Skia runtime shader.
/// </summary>
public class EtherealBackground : Control
{
    private const string RibbonBackgroundColorKey = "AppBrush.Surface.AppPrimary";
    private const string RibbonPalette0ColorKey = "AppBrush.Surface.AppPrimary.Palette0";
    private const string RibbonPalette4ColorKey = "AppBrush.Surface.AppPrimary.Palette4";

    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer;
    private readonly SKRuntimeEffect _effect;
    private Window? _animationWindow;
    private IDisposable? _settingsSubscription;
    private ThemeVariant? _lastThemeVariant;
    private bool _isAttachedToVisualTree;
    private bool _isApplicationActive = true;

    private TopBarAnimationPattern _pattern = TopBarAnimationSettings.DefaultPattern;
    private float _speed = (float)TopBarAnimationSettings.DefaultEtherealSpeed;
    private float _flowSpeed = (float)TopBarAnimationSettings.DefaultEtherealFlowSpeed;
    private float _brightness = (float)TopBarAnimationSettings.DefaultEtherealBrightness;
    private float _iterations = (float)TopBarAnimationSettings.DefaultEtherealIterations;
    private float _stepBase = (float)TopBarAnimationSettings.DefaultEtherealStepBase;
    private float _stepGrowth = (float)TopBarAnimationSettings.DefaultEtherealStepGrowth;
    private float _detailStrength = (float)TopBarAnimationSettings.DefaultEtherealDetailStrength;
    private float _verticalSquash = (float)TopBarAnimationSettings.DefaultEtherealVerticalSquash;
    private float _falloff = (float)TopBarAnimationSettings.DefaultEtherealFalloff;
    private float _bandHeight = (float)TopBarAnimationSettings.DefaultEtherealBandHeight;
    private float _bandSoftness = (float)TopBarAnimationSettings.DefaultEtherealBandSoftness;
    private float _lightCenterX = (float)TopBarAnimationSettings.DefaultEtherealLightCenterX;
    private float[] _colorTint =
    [
        (float)TopBarAnimationSettings.DefaultEtherealTintRed,
        (float)TopBarAnimationSettings.DefaultEtherealTintGreen,
        (float)TopBarAnimationSettings.DefaultEtherealTintBlue
    ];
    private float[] _tintWeights =
    [
        (float)TopBarAnimationSettings.DefaultEtherealTintRed,
        (float)TopBarAnimationSettings.DefaultEtherealTintGreen,
        (float)TopBarAnimationSettings.DefaultEtherealTintBlue
    ];
    private float[] _themeTint = [178f / 255f, 106f / 255f, 232f / 255f];
    private float[] _smokeColor = [72f / 255f, 40f / 255f, 112f / 255f];
    private float[] _backgroundColor = [22f / 255f, 22f / 255f, 26f / 255f];
    private float _smokeMix;
    private float _smokeStrength = 0.65f;

    private const string Sksl = @"uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_eth_smoke_color;
uniform float u_eth_smoke_mix;
uniform float u_eth_smoke_strength;
uniform float u_eth_speed;
uniform float u_eth_flow_speed;
uniform float u_eth_brightness;
uniform float u_eth_iterations;
uniform float u_eth_step_base;
uniform float u_eth_step_growth;
uniform float u_eth_detail_strength;
uniform float u_eth_vertical_squash;
uniform float u_eth_falloff;
uniform vec3 u_eth_color_tint;
uniform float u_eth_band_height;
uniform float u_eth_band_softness;
uniform float u_eth_light_center_x;

const int MAX_MARCH = 80;
const int MAX_DETAIL = 6;

vec3 tanh3(vec3 x) {
    vec3 e2 = exp(2.0 * x);
    return (e2 - 1.0) / (e2 + 1.0);
}

vec4 main(vec2 fragCoord) {
    vec2 screenUV = fragCoord / u_resolution.xy;
    float t = u_time * u_eth_speed;

    vec2 center = vec2(u_resolution.x * u_eth_light_center_x, u_resolution.y * 0.5);
    vec2 u = (fragCoord - center) / max(u_resolution.y, 0.0001);
    u = u.yx;
    u.x *= u_eth_vertical_squash;

    float d = 0.0;
    float s = 0.0;
    vec4 o = vec4(0.0);

    for (int k = 0; k < MAX_MARCH; ++k) {
        if (float(k) >= u_eth_iterations) {
            break;
        }

        vec3 p = vec3(u * d, d);
        p.z += t * u_eth_flow_speed;
        s = p.x + 2.0;

        float n = 0.6;
        for (int m = 0; m < MAX_DETAIL; ++m) {
            if (n >= 24.0) {
                break;
            }

            s -= abs(dot(sin(p.z + t + p * n), vec3(0.7))) * u_eth_detail_strength / n;
            n += n;
        }

        s = u_eth_step_base + abs(s) * u_eth_step_growth;
        d += s;
        o += 1.0 / s;
    }

    float denom = d * 2000.0 * (length(u) * u_eth_falloff + 0.001);
    vec3 ethereal = tanh3(u_eth_color_tint * o.rgb / denom * u_eth_brightness);

    float distFromCenter = abs(screenUV.y - 0.5);
    float bandMask = 1.0 - smoothstep(
        u_eth_band_height * 0.5,
        u_eth_band_height * 0.5 + u_eth_band_softness,
        distFromCenter);

    vec3 additiveColor = u_background_color + ethereal * bandMask;
    float smokeDensity = max(max(ethereal.r, ethereal.g), ethereal.b) * bandMask;
    vec3 smokeColor = mix(
        u_background_color,
        u_eth_smoke_color,
        clamp(smokeDensity * u_eth_smoke_strength, 0.0, 1.0));
    vec3 color = mix(additiveColor, smokeColor, u_eth_smoke_mix);
    return vec4(color, 1.0);
}";

    /// <summary>
    /// Initializes a new instance of the <see cref="EtherealBackground"/> class.
    /// </summary>
    public EtherealBackground()
    {
        _effect = SKRuntimeEffect.CreateShader(Sksl, out var errors)
            ?? throw new Exception($"SkSL compile error: {errors}");

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, __) => InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttachedToVisualTree = true;
        SubscribeToWindowActivity();
        SubscribeToSettings();
        UpdateAnimationState();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _isAttachedToVisualTree = false;
        UnsubscribeFromWindowActivity();
        StopAnimation();

        _settingsSubscription?.Dispose();
        _settingsSubscription = null;
    }

    public override void Render(DrawingContext context)
    {
        if (_pattern != TopBarAnimationPattern.Ethereal)
        {
            return;
        }

        UpdateThemeColorsIfNeeded();

        var rect = new Rect(Bounds.Size);
        context.Custom(new EtherealOp(
            rect,
            _effect,
            (float)_clock.Elapsed.TotalSeconds,
            _backgroundColor,
            _smokeColor,
            _smokeMix,
            _smokeStrength,
            _speed,
            _flowSpeed,
            _brightness,
            _iterations,
            _stepBase,
            _stepGrowth,
            _detailStrength,
            _verticalSquash,
            _falloff,
            _colorTint,
            _bandHeight,
            _bandSoftness,
            _lightCenterX));
    }

    private void SubscribeToSettings()
    {
        if (_settingsSubscription != null)
        {
            return;
        }

        UserSettings? userSettings = Locator.Current.GetService<UserSettings>();
        TopBarAnimationSettings? settings = userSettings?.TopBarAnimation;
        if (settings == null)
        {
            return;
        }

        ApplyAnimationSettings(settings);
        _settingsSubscription = settings
            .Changed
            .Subscribe(_ =>
            {
                ApplyAnimationSettings(settings);
                UpdateAnimationState();
                InvalidateVisual();
            });
    }

    private void ApplyAnimationSettings(TopBarAnimationSettings settings)
    {
        _pattern = settings.Pattern;
        _speed = (float)Math.Clamp(settings.EtherealSpeed, TopBarAnimationSettings.MinEtherealSpeed, TopBarAnimationSettings.MaxEtherealSpeed);
        _flowSpeed = (float)Math.Clamp(settings.EtherealFlowSpeed, TopBarAnimationSettings.MinEtherealFlowSpeed, TopBarAnimationSettings.MaxEtherealFlowSpeed);
        _brightness = (float)Math.Clamp(settings.EtherealBrightness, TopBarAnimationSettings.MinEtherealBrightness, TopBarAnimationSettings.MaxEtherealBrightness);
        _iterations = (float)Math.Clamp(settings.EtherealIterations, TopBarAnimationSettings.MinEtherealIterations, TopBarAnimationSettings.MaxEtherealIterations);
        _stepBase = (float)Math.Clamp(settings.EtherealStepBase, TopBarAnimationSettings.MinEtherealStepBase, TopBarAnimationSettings.MaxEtherealStepBase);
        _stepGrowth = (float)Math.Clamp(settings.EtherealStepGrowth, TopBarAnimationSettings.MinEtherealStepGrowth, TopBarAnimationSettings.MaxEtherealStepGrowth);
        _detailStrength = (float)Math.Clamp(settings.EtherealDetailStrength, TopBarAnimationSettings.MinEtherealDetailStrength, TopBarAnimationSettings.MaxEtherealDetailStrength);
        _verticalSquash = (float)Math.Clamp(settings.EtherealVerticalSquash, TopBarAnimationSettings.MinEtherealVerticalSquash, TopBarAnimationSettings.MaxEtherealVerticalSquash);
        _falloff = (float)Math.Clamp(settings.EtherealFalloff, TopBarAnimationSettings.MinEtherealFalloff, TopBarAnimationSettings.MaxEtherealFalloff);
        _bandHeight = (float)Math.Clamp(settings.EtherealBandHeight, TopBarAnimationSettings.MinEtherealBandHeight, TopBarAnimationSettings.MaxEtherealBandHeight);
        _bandSoftness = (float)Math.Clamp(settings.EtherealBandSoftness, TopBarAnimationSettings.MinEtherealBandSoftness, TopBarAnimationSettings.MaxEtherealBandSoftness);
        _lightCenterX = (float)Math.Clamp(settings.EtherealLightCenterX, TopBarAnimationSettings.MinEtherealLightCenterX, TopBarAnimationSettings.MaxEtherealLightCenterX);
        _tintWeights =
        [
            (float)Math.Clamp(settings.EtherealTintRed, TopBarAnimationSettings.MinEtherealTintRed, TopBarAnimationSettings.MaxEtherealTintRed),
            (float)Math.Clamp(settings.EtherealTintGreen, TopBarAnimationSettings.MinEtherealTintGreen, TopBarAnimationSettings.MaxEtherealTintGreen),
            (float)Math.Clamp(settings.EtherealTintBlue, TopBarAnimationSettings.MinEtherealTintBlue, TopBarAnimationSettings.MaxEtherealTintBlue)
        ];
        UpdateColorTint();
    }

    private void SubscribeToWindowActivity()
    {
        if (TopLevel.GetTopLevel(this) is not Window window || ReferenceEquals(_animationWindow, window))
        {
            return;
        }

        UnsubscribeFromWindowActivity();
        _animationWindow = window;
        _isApplicationActive = ApplicationWindowActivity.HasActiveWindow(window);
        window.Activated += OnWindowActivated;
        window.Deactivated += OnWindowDeactivated;
    }

    private void UnsubscribeFromWindowActivity()
    {
        if (_animationWindow == null)
        {
            _isApplicationActive = true;
            return;
        }

        _animationWindow.Activated -= OnWindowActivated;
        _animationWindow.Deactivated -= OnWindowDeactivated;
        _animationWindow = null;
        _isApplicationActive = true;
    }

    private void OnWindowActivated(object? sender, EventArgs e)
    {
        _isApplicationActive = true;
        UpdateAnimationState();
        InvalidateVisual();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_animationWindow == null)
            {
                return;
            }

            _isApplicationActive = ApplicationWindowActivity.HasActiveWindow(_animationWindow);
            UpdateAnimationState();
        });
    }

    private void UpdateAnimationState()
    {
        if (_isAttachedToVisualTree && _isApplicationActive && _pattern == TopBarAnimationPattern.Ethereal)
        {
            StartAnimation();
        }
        else
        {
            StopAnimation();
        }
    }

    private void StartAnimation()
    {
        if (!_clock.IsRunning)
        {
            _clock.Start();
        }

        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
    }

    private void StopAnimation()
    {
        if (_timer.IsEnabled)
        {
            _timer.Stop();
        }

        if (_clock.IsRunning)
        {
            _clock.Stop();
        }
    }

    private void UpdateThemeColorsIfNeeded()
    {
        ThemeVariant? currentTheme = ActualThemeVariant;
        if (Equals(currentTheme, _lastThemeVariant))
        {
            return;
        }

        _lastThemeVariant = currentTheme;
        _backgroundColor = ToUniform(ResolveRibbonColor(
            RibbonBackgroundColorKey,
            Color.FromArgb(255, 22, 22, 26)));
        _smokeColor = ToUniform(ResolveRibbonColor(
            RibbonPalette0ColorKey,
            Color.FromArgb(255, 72, 40, 112)));
        _themeTint = ToUniform(ResolveRibbonColor(
            RibbonPalette4ColorKey,
            Color.FromArgb(255, 178, 106, 232)));
        _smokeMix = IsLightSmokeTheme(currentTheme) ? 1f : 0f;
        _smokeStrength = Equals(currentTheme, Semi.Avalonia.SemiTheme.Desert) ? 0.55f : 0.65f;
        UpdateColorTint();
    }

    private Color ResolveRibbonColor(string key, Color fallback)
    {
        if (!this.TryFindResource(key, ActualThemeVariant, out object? value))
        {
            return fallback;
        }

        if (value is Color color)
        {
            return color;
        }

        if (value is ISolidColorBrush brush)
        {
            return brush.Color;
        }

        return fallback;
    }

    private static float[] ToUniform(Color color)
    {
        return
        [
            color.R / 255f,
            color.G / 255f,
            color.B / 255f
        ];
    }

    private void UpdateColorTint()
    {
        _colorTint =
        [
            _themeTint[0] * _tintWeights[0],
            _themeTint[1] * _tintWeights[1],
            _themeTint[2] * _tintWeights[2]
        ];
    }

    private static bool IsLightSmokeTheme(ThemeVariant? theme)
    {
        return Equals(theme, ThemeVariant.Light)
            || Equals(theme, ThemeVariant.Default)
            || Equals(theme, Semi.Avalonia.SemiTheme.Desert);
    }

    private sealed class EtherealOp : ICustomDrawOperation
    {
        private readonly Rect _rect;
        private readonly SKRuntimeEffect _effect;
        private readonly float _time;
        private readonly float[] _backgroundColor;
        private readonly float[] _smokeColor;
        private readonly float _smokeMix;
        private readonly float _smokeStrength;
        private readonly float _speed;
        private readonly float _flowSpeed;
        private readonly float _brightness;
        private readonly float _iterations;
        private readonly float _stepBase;
        private readonly float _stepGrowth;
        private readonly float _detailStrength;
        private readonly float _verticalSquash;
        private readonly float _falloff;
        private readonly float[] _colorTint;
        private readonly float _bandHeight;
        private readonly float _bandSoftness;
        private readonly float _lightCenterX;

        public EtherealOp(
            Rect rect,
            SKRuntimeEffect effect,
            float time,
            float[] backgroundColor,
            float[] smokeColor,
            float smokeMix,
            float smokeStrength,
            float speed,
            float flowSpeed,
            float brightness,
            float iterations,
            float stepBase,
            float stepGrowth,
            float detailStrength,
            float verticalSquash,
            float falloff,
            float[] colorTint,
            float bandHeight,
            float bandSoftness,
            float lightCenterX)
        {
            _rect = rect;
            _effect = effect;
            _time = time;
            _backgroundColor = backgroundColor;
            _smokeColor = smokeColor;
            _smokeMix = smokeMix;
            _smokeStrength = smokeStrength;
            _speed = speed;
            _flowSpeed = flowSpeed;
            _brightness = brightness;
            _iterations = iterations;
            _stepBase = stepBase;
            _stepGrowth = stepGrowth;
            _detailStrength = detailStrength;
            _verticalSquash = verticalSquash;
            _falloff = falloff;
            _colorTint = colorTint;
            _bandHeight = bandHeight;
            _bandSoftness = bandSoftness;
            _lightCenterX = lightCenterX;
        }

        public Rect Bounds => _rect;

        public void Dispose()
        {
        }

        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

        public bool HitTest(Point p) => false;

        public void Render(ImmediateDrawingContext context)
        {
            var skia = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (skia is null || _rect.Width <= 0 || _rect.Height <= 0)
            {
                return;
            }

            using var lease = skia.Lease();
            var canvas = lease.SkCanvas;

            canvas.Save();
            canvas.Translate((float)_rect.X, (float)_rect.Y);

            var uniforms = new SKRuntimeEffectUniforms(_effect);
            uniforms["u_time"] = _time;
            uniforms["u_resolution"] = new[] { (float)_rect.Width, (float)_rect.Height };
            uniforms["u_background_color"] = _backgroundColor;
            uniforms["u_eth_smoke_color"] = _smokeColor;
            uniforms["u_eth_smoke_mix"] = _smokeMix;
            uniforms["u_eth_smoke_strength"] = _smokeStrength;
            uniforms["u_eth_speed"] = _speed;
            uniforms["u_eth_flow_speed"] = _flowSpeed;
            uniforms["u_eth_brightness"] = _brightness;
            uniforms["u_eth_iterations"] = _iterations;
            uniforms["u_eth_step_base"] = _stepBase;
            uniforms["u_eth_step_growth"] = _stepGrowth;
            uniforms["u_eth_detail_strength"] = _detailStrength;
            uniforms["u_eth_vertical_squash"] = _verticalSquash;
            uniforms["u_eth_falloff"] = _falloff;
            uniforms["u_eth_color_tint"] = _colorTint;
            uniforms["u_eth_band_height"] = _bandHeight;
            uniforms["u_eth_band_softness"] = _bandSoftness;
            uniforms["u_eth_light_center_x"] = _lightCenterX;

            using var shader = _effect.ToShader(uniforms);
            using var paint = new SKPaint { Shader = shader };
            canvas.DrawRect(0, 0, (float)_rect.Width, (float)_rect.Height, paint);
            canvas.Restore();
        }
    }
}
