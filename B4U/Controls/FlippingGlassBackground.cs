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
/// Renders the animated flipping-glass orb field used by the top bar.
/// </summary>
public class FlippingGlassBackground : Control
{
    private const string BackgroundColorKey = "AppBrush.Surface.AppPrimary";
    private const string SmokeColorKey = "AppBrush.Surface.AppPrimary.Palette0";

    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer;
    private readonly SKRuntimeEffect _effect;
    private Window? _animationWindow;
    private IDisposable? _settingsSubscription;
    private ThemeVariant? _lastThemeVariant;
    private bool _isAttachedToVisualTree;
    private bool _isApplicationActive = true;

    private TopBarAnimationPattern _pattern = TopBarAnimationSettings.DefaultPattern;
    private int _orbCount = TopBarAnimationSettings.DefaultFlippingGlassOrbCount;
    private float _zoom = (float)TopBarAnimationSettings.DefaultFlippingGlassZoom;
    private float _animationSpeed = (float)TopBarAnimationSettings.DefaultFlippingGlassAnimationSpeed;
    private float _shearStrength = (float)TopBarAnimationSettings.DefaultFlippingGlassShearStrength;
    private float _warpIndexDivisor = (float)TopBarAnimationSettings.DefaultFlippingGlassWarpIndexDivisor;
    private float _warpStrength = (float)TopBarAnimationSettings.DefaultFlippingGlassWarpStrength;
    private float _warpXFrequency = (float)TopBarAnimationSettings.DefaultFlippingGlassWarpXFrequency;
    private float _warpYFrequency = (float)TopBarAnimationSettings.DefaultFlippingGlassWarpYFrequency;
    private float _warpTimeDivisor = (float)TopBarAnimationSettings.DefaultFlippingGlassWarpTimeDivisor;
    private float _orbScale = (float)TopBarAnimationSettings.DefaultFlippingGlassOrbScale;
    private float _orbDepth = (float)TopBarAnimationSettings.DefaultFlippingGlassOrbDepth;
    private float _pathMultiplier = (float)TopBarAnimationSettings.DefaultFlippingGlassPathMultiplier;
    private float _pathFrequency = (float)TopBarAnimationSettings.DefaultFlippingGlassPathFrequency;
    private float _pathYFrequency = (float)TopBarAnimationSettings.DefaultFlippingGlassPathYFrequency;
    private float _fieldFrequency = (float)TopBarAnimationSettings.DefaultFlippingGlassFieldFrequency;
    private float _pathTimeDivisor = (float)TopBarAnimationSettings.DefaultFlippingGlassPathTimeDivisor;
    private float _colorPhase = (float)TopBarAnimationSettings.DefaultFlippingGlassColorPhase;
    private float _colorCycle = (float)TopBarAnimationSettings.DefaultFlippingGlassColorCycle;
    private float _colorSpread = (float)TopBarAnimationSettings.DefaultFlippingGlassColorSpread;
    private float[] _colorAxis =
    [
        (float)TopBarAnimationSettings.DefaultFlippingGlassColorAxisRed,
        (float)TopBarAnimationSettings.DefaultFlippingGlassColorAxisGreen,
        (float)TopBarAnimationSettings.DefaultFlippingGlassColorAxisBlue
    ];
    private float _brightness = (float)TopBarAnimationSettings.DefaultFlippingGlassBrightness;
    private float _gamma = (float)TopBarAnimationSettings.DefaultFlippingGlassGamma;
    private float _rotation = (float)TopBarAnimationSettings.DefaultFlippingGlassRotation;
    private float[] _backgroundColor = [22f / 255f, 22f / 255f, 26f / 255f];
    private float[] _smokeColor = [72f / 255f, 40f / 255f, 112f / 255f];
    private float _smokeMix;
    private float _smokeStrength = 0.65f;

    private const string Sksl = @"uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_flip_smoke_color;
uniform float u_flip_smoke_mix;
uniform float u_flip_smoke_strength;
uniform float u_flip_orb_count;
uniform float u_flip_zoom;
uniform float u_flip_animation_speed;
uniform float u_flip_shear_strength;
uniform float u_flip_warp_index_divisor;
uniform float u_flip_warp_strength;
uniform float u_flip_warp_x_frequency;
uniform float u_flip_warp_y_frequency;
uniform float u_flip_warp_time_divisor;
uniform float u_flip_orb_scale;
uniform float u_flip_orb_depth;
uniform float u_flip_path_multiplier;
uniform float u_flip_path_frequency;
uniform float u_flip_path_y_frequency;
uniform float u_flip_field_frequency;
uniform float u_flip_path_time_divisor;
uniform float u_flip_color_phase;
uniform float u_flip_color_cycle;
uniform float u_flip_color_spread;
uniform vec3 u_flip_color_axis;
uniform float u_flip_brightness;
uniform float u_flip_gamma;
uniform float u_flip_rotation;

const int MAX_ORB_COUNT = 64;
const float PI = 3.141592;

vec4 main(vec2 fragCoord) {
    vec2 safeResolution = max(u_resolution, vec2(0.0001));
    vec2 uv = (2.0 * fragCoord - safeResolution) / safeResolution.y;
    float rotation = u_flip_rotation * PI / 180.0;
    float cosine = cos(rotation);
    float sine = sin(rotation);
    uv = mat2(cosine, -sine, sine, cosine) * uv;
    uv *= u_flip_zoom;

    float orbCount = clamp(
        floor(u_flip_orb_count + 0.5),
        1.0,
        float(MAX_ORB_COUNT));
    float animationTime = u_time * u_flip_animation_speed;
    vec3 glass = vec3(0.0);

    for (int orbIndex = 0; orbIndex < MAX_ORB_COUNT; ++orbIndex) {
        float i = float(orbIndex);
        if (i >= orbCount) {
            break;
        }

        uv.y -= i * u_flip_shear_strength * uv.x;
        uv.x += i / max(u_flip_warp_index_divisor, 0.0001)
            * sin(uv.x / max(u_flip_warp_x_frequency, 0.0001) + animationTime)
            * u_flip_warp_strength
            * cos(uv.y / max(u_flip_warp_y_frequency, 0.0001)
                + animationTime / max(u_flip_warp_time_divisor, 0.0001))
            * u_flip_warp_strength;

        float pathTime = u_flip_path_frequency * i * PI / orbCount
            * u_flip_path_multiplier
            + animationTime / max(u_flip_path_time_divisor, 0.0001);
        float x = -tan(pathTime);
        float y = sin(pathTime / max(u_flip_path_y_frequency, 0.0001));
        float field = sin(
            PI * sin(uv.x / max(u_flip_field_frequency, 0.0001)
                + animationTime / max(u_flip_path_time_divisor, 0.0001)));
        float safeField = abs(field) < 0.0001
            ? (field < 0.0 ? -0.0001 : 0.0001)
            : field;
        vec2 p = (u_flip_orb_scale * vec2(x, y)) / safeField;

        vec3 color = cos(
            u_flip_color_axis * PI * u_flip_color_spread
            + PI * (u_flip_color_phase
                + i / max(u_flip_color_cycle, 0.0001))) * 0.5 + 0.5;
        float distanceToOrb = length(uv - p * u_flip_orb_depth);
        glass += i / 40.0 * 55.94 / max(distanceToOrb, 0.0001) * color;
    }

    glass = pow(max(glass * u_flip_brightness, vec3(0.0)), vec3(u_flip_gamma));
    vec3 additiveColor = u_background_color + glass;
    float glassDensity = max(max(glass.r, glass.g), glass.b);
    vec3 smokeColor = mix(
        u_background_color,
        u_flip_smoke_color,
        clamp(glassDensity * u_flip_smoke_strength, 0.0, 1.0));
    return vec4(mix(additiveColor, smokeColor, u_flip_smoke_mix), 1.0);
}";

    /// <summary>
    /// Initializes a new instance of the <see cref="FlippingGlassBackground"/> class.
    /// </summary>
    public FlippingGlassBackground()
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
        if (_pattern != TopBarAnimationPattern.FlippingGlass)
        {
            return;
        }

        UpdateThemeColorsIfNeeded();

        var rect = new Rect(Bounds.Size);
        context.Custom(new FlippingGlassOp(
            rect,
            _effect,
            (float)_clock.Elapsed.TotalSeconds,
            _backgroundColor,
            _smokeColor,
            _smokeMix,
            _smokeStrength,
            _orbCount,
            _zoom,
            _animationSpeed,
            _shearStrength,
            _warpIndexDivisor,
            _warpStrength,
            _warpXFrequency,
            _warpYFrequency,
            _warpTimeDivisor,
            _orbScale,
            _orbDepth,
            _pathMultiplier,
            _pathFrequency,
            _pathYFrequency,
            _fieldFrequency,
            _pathTimeDivisor,
            _colorPhase,
            _colorCycle,
            _colorSpread,
            _colorAxis,
            _brightness,
            _gamma,
            _rotation));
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
        _orbCount = Math.Clamp(
            settings.FlippingGlassOrbCount,
            TopBarAnimationSettings.MinFlippingGlassOrbCount,
            TopBarAnimationSettings.MaxFlippingGlassOrbCount);
        _zoom = (float)Math.Clamp(settings.FlippingGlassZoom, TopBarAnimationSettings.MinFlippingGlassZoom, TopBarAnimationSettings.MaxFlippingGlassZoom);
        _animationSpeed = (float)Math.Clamp(settings.FlippingGlassAnimationSpeed, TopBarAnimationSettings.MinFlippingGlassAnimationSpeed, TopBarAnimationSettings.MaxFlippingGlassAnimationSpeed);
        _shearStrength = (float)Math.Clamp(settings.FlippingGlassShearStrength, TopBarAnimationSettings.MinFlippingGlassShearStrength, TopBarAnimationSettings.MaxFlippingGlassShearStrength);
        _warpIndexDivisor = (float)Math.Clamp(settings.FlippingGlassWarpIndexDivisor, TopBarAnimationSettings.MinFlippingGlassWarpIndexDivisor, TopBarAnimationSettings.MaxFlippingGlassWarpIndexDivisor);
        _warpStrength = (float)Math.Clamp(settings.FlippingGlassWarpStrength, TopBarAnimationSettings.MinFlippingGlassWarpStrength, TopBarAnimationSettings.MaxFlippingGlassWarpStrength);
        _warpXFrequency = (float)Math.Clamp(settings.FlippingGlassWarpXFrequency, TopBarAnimationSettings.MinFlippingGlassWarpXFrequency, TopBarAnimationSettings.MaxFlippingGlassWarpXFrequency);
        _warpYFrequency = (float)Math.Clamp(settings.FlippingGlassWarpYFrequency, TopBarAnimationSettings.MinFlippingGlassWarpYFrequency, TopBarAnimationSettings.MaxFlippingGlassWarpYFrequency);
        _warpTimeDivisor = (float)Math.Clamp(settings.FlippingGlassWarpTimeDivisor, TopBarAnimationSettings.MinFlippingGlassWarpTimeDivisor, TopBarAnimationSettings.MaxFlippingGlassWarpTimeDivisor);
        _orbScale = (float)Math.Clamp(settings.FlippingGlassOrbScale, TopBarAnimationSettings.MinFlippingGlassOrbScale, TopBarAnimationSettings.MaxFlippingGlassOrbScale);
        _orbDepth = (float)Math.Clamp(settings.FlippingGlassOrbDepth, TopBarAnimationSettings.MinFlippingGlassOrbDepth, TopBarAnimationSettings.MaxFlippingGlassOrbDepth);
        _pathMultiplier = (float)Math.Clamp(settings.FlippingGlassPathMultiplier, TopBarAnimationSettings.MinFlippingGlassPathMultiplier, TopBarAnimationSettings.MaxFlippingGlassPathMultiplier);
        _pathFrequency = (float)Math.Clamp(settings.FlippingGlassPathFrequency, TopBarAnimationSettings.MinFlippingGlassPathFrequency, TopBarAnimationSettings.MaxFlippingGlassPathFrequency);
        _pathYFrequency = (float)Math.Clamp(settings.FlippingGlassPathYFrequency, TopBarAnimationSettings.MinFlippingGlassPathYFrequency, TopBarAnimationSettings.MaxFlippingGlassPathYFrequency);
        _fieldFrequency = (float)Math.Clamp(settings.FlippingGlassFieldFrequency, TopBarAnimationSettings.MinFlippingGlassFieldFrequency, TopBarAnimationSettings.MaxFlippingGlassFieldFrequency);
        _pathTimeDivisor = (float)Math.Clamp(settings.FlippingGlassPathTimeDivisor, TopBarAnimationSettings.MinFlippingGlassPathTimeDivisor, TopBarAnimationSettings.MaxFlippingGlassPathTimeDivisor);
        _colorPhase = (float)Math.Clamp(settings.FlippingGlassColorPhase, TopBarAnimationSettings.MinFlippingGlassColorPhase, TopBarAnimationSettings.MaxFlippingGlassColorPhase);
        _colorCycle = (float)Math.Clamp(settings.FlippingGlassColorCycle, TopBarAnimationSettings.MinFlippingGlassColorCycle, TopBarAnimationSettings.MaxFlippingGlassColorCycle);
        _colorSpread = (float)Math.Clamp(settings.FlippingGlassColorSpread, TopBarAnimationSettings.MinFlippingGlassColorSpread, TopBarAnimationSettings.MaxFlippingGlassColorSpread);
        _colorAxis =
        [
            (float)Math.Clamp(settings.FlippingGlassColorAxisRed, TopBarAnimationSettings.MinFlippingGlassColorAxis, TopBarAnimationSettings.MaxFlippingGlassColorAxis),
            (float)Math.Clamp(settings.FlippingGlassColorAxisGreen, TopBarAnimationSettings.MinFlippingGlassColorAxis, TopBarAnimationSettings.MaxFlippingGlassColorAxis),
            (float)Math.Clamp(settings.FlippingGlassColorAxisBlue, TopBarAnimationSettings.MinFlippingGlassColorAxis, TopBarAnimationSettings.MaxFlippingGlassColorAxis)
        ];
        _brightness = (float)Math.Clamp(settings.FlippingGlassBrightness, TopBarAnimationSettings.MinFlippingGlassBrightness, TopBarAnimationSettings.MaxFlippingGlassBrightness);
        _gamma = (float)Math.Clamp(settings.FlippingGlassGamma, TopBarAnimationSettings.MinFlippingGlassGamma, TopBarAnimationSettings.MaxFlippingGlassGamma);
        _rotation = (float)Math.Clamp(settings.FlippingGlassRotation, TopBarAnimationSettings.MinFlippingGlassRotation, TopBarAnimationSettings.MaxFlippingGlassRotation);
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
        if (_isAttachedToVisualTree && _isApplicationActive && _pattern == TopBarAnimationPattern.FlippingGlass)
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
        _backgroundColor = ToUniform(ResolveBackgroundColor(
            BackgroundColorKey,
            Color.FromArgb(255, 22, 22, 26)));
        _smokeColor = ToUniform(ResolveBackgroundColor(
            SmokeColorKey,
            Color.FromArgb(255, 72, 40, 112)));
        _smokeMix = IsLightSmokeTheme(currentTheme) ? 1f : 0f;
        _smokeStrength = Equals(currentTheme, Semi.Avalonia.SemiTheme.Desert) ? 0.55f : 0.65f;
    }

    private Color ResolveBackgroundColor(string key, Color fallback)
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

    private static bool IsLightSmokeTheme(ThemeVariant? theme)
    {
        return Equals(theme, ThemeVariant.Light)
            || Equals(theme, ThemeVariant.Default)
            || Equals(theme, Semi.Avalonia.SemiTheme.Desert);
    }

    private sealed class FlippingGlassOp : ICustomDrawOperation
    {
        private readonly Rect _rect;
        private readonly SKRuntimeEffect _effect;
        private readonly float _time;
        private readonly float[] _backgroundColor;
        private readonly float[] _smokeColor;
        private readonly float _smokeMix;
        private readonly float _smokeStrength;
        private readonly int _orbCount;
        private readonly float _zoom;
        private readonly float _animationSpeed;
        private readonly float _shearStrength;
        private readonly float _warpIndexDivisor;
        private readonly float _warpStrength;
        private readonly float _warpXFrequency;
        private readonly float _warpYFrequency;
        private readonly float _warpTimeDivisor;
        private readonly float _orbScale;
        private readonly float _orbDepth;
        private readonly float _pathMultiplier;
        private readonly float _pathFrequency;
        private readonly float _pathYFrequency;
        private readonly float _fieldFrequency;
        private readonly float _pathTimeDivisor;
        private readonly float _colorPhase;
        private readonly float _colorCycle;
        private readonly float _colorSpread;
        private readonly float[] _colorAxis;
        private readonly float _brightness;
        private readonly float _gamma;
        private readonly float _rotation;

        public FlippingGlassOp(
            Rect rect,
            SKRuntimeEffect effect,
            float time,
            float[] backgroundColor,
            float[] smokeColor,
            float smokeMix,
            float smokeStrength,
            int orbCount,
            float zoom,
            float animationSpeed,
            float shearStrength,
            float warpIndexDivisor,
            float warpStrength,
            float warpXFrequency,
            float warpYFrequency,
            float warpTimeDivisor,
            float orbScale,
            float orbDepth,
            float pathMultiplier,
            float pathFrequency,
            float pathYFrequency,
            float fieldFrequency,
            float pathTimeDivisor,
            float colorPhase,
            float colorCycle,
            float colorSpread,
            float[] colorAxis,
            float brightness,
            float gamma,
            float rotation)
        {
            _rect = rect;
            _effect = effect;
            _time = time;
            _backgroundColor = backgroundColor;
            _smokeColor = smokeColor;
            _smokeMix = smokeMix;
            _smokeStrength = smokeStrength;
            _orbCount = orbCount;
            _zoom = zoom;
            _animationSpeed = animationSpeed;
            _shearStrength = shearStrength;
            _warpIndexDivisor = warpIndexDivisor;
            _warpStrength = warpStrength;
            _warpXFrequency = warpXFrequency;
            _warpYFrequency = warpYFrequency;
            _warpTimeDivisor = warpTimeDivisor;
            _orbScale = orbScale;
            _orbDepth = orbDepth;
            _pathMultiplier = pathMultiplier;
            _pathFrequency = pathFrequency;
            _pathYFrequency = pathYFrequency;
            _fieldFrequency = fieldFrequency;
            _pathTimeDivisor = pathTimeDivisor;
            _colorPhase = colorPhase;
            _colorCycle = colorCycle;
            _colorSpread = colorSpread;
            _colorAxis = colorAxis;
            _brightness = brightness;
            _gamma = gamma;
            _rotation = rotation;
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
            uniforms["u_flip_smoke_color"] = _smokeColor;
            uniforms["u_flip_smoke_mix"] = _smokeMix;
            uniforms["u_flip_smoke_strength"] = _smokeStrength;
            uniforms["u_flip_orb_count"] = (float)_orbCount;
            uniforms["u_flip_zoom"] = _zoom;
            uniforms["u_flip_animation_speed"] = _animationSpeed;
            uniforms["u_flip_shear_strength"] = _shearStrength;
            uniforms["u_flip_warp_index_divisor"] = _warpIndexDivisor;
            uniforms["u_flip_warp_strength"] = _warpStrength;
            uniforms["u_flip_warp_x_frequency"] = _warpXFrequency;
            uniforms["u_flip_warp_y_frequency"] = _warpYFrequency;
            uniforms["u_flip_warp_time_divisor"] = _warpTimeDivisor;
            uniforms["u_flip_orb_scale"] = _orbScale;
            uniforms["u_flip_orb_depth"] = _orbDepth;
            uniforms["u_flip_path_multiplier"] = _pathMultiplier;
            uniforms["u_flip_path_frequency"] = _pathFrequency;
            uniforms["u_flip_path_y_frequency"] = _pathYFrequency;
            uniforms["u_flip_field_frequency"] = _fieldFrequency;
            uniforms["u_flip_path_time_divisor"] = _pathTimeDivisor;
            uniforms["u_flip_color_phase"] = _colorPhase;
            uniforms["u_flip_color_cycle"] = _colorCycle;
            uniforms["u_flip_color_spread"] = _colorSpread;
            uniforms["u_flip_color_axis"] = _colorAxis;
            uniforms["u_flip_brightness"] = _brightness;
            uniforms["u_flip_gamma"] = _gamma;
            uniforms["u_flip_rotation"] = _rotation;

            using var shader = _effect.ToShader(uniforms);
            using var paint = new SKPaint { Shader = shader };
            canvas.DrawRect(0, 0, (float)_rect.Width, (float)_rect.Height, paint);
            canvas.Restore();
        }
    }
}
