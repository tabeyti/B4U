using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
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
/// Renders a muted animated ribbon background using a Skia runtime shader.
/// </summary>
public class RibbonBackground : Control
{
    private const string RibbonBackgroundColorKey = "AppBrush.Surface.AppPrimary";
    private const string RibbonPalette0ColorKey = "AppBrush.Surface.AppPrimary.Palette0";
    private const string RibbonPalette1ColorKey = "AppBrush.Surface.AppPrimary.Palette1";
    private const string RibbonPalette2ColorKey = "AppBrush.Surface.AppPrimary.Palette2";
    private const string RibbonPalette3ColorKey = "AppBrush.Surface.AppPrimary.Palette3";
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
    private int _ribbonCount = TopBarAnimationSettings.DefaultRibbonCount;
    private float _edgeGlowStrength = (float)TopBarAnimationSettings.DefaultEdgeGlowStrength;
    private float _animationSpeed = (float)TopBarAnimationSettings.DefaultAnimationSpeed;
    private float _waveAmplitude = (float)TopBarAnimationSettings.DefaultWaveAmplitude;
    private float _waveFrequency = (float)TopBarAnimationSettings.DefaultWaveFrequency;
    private float _waveDetail = (float)TopBarAnimationSettings.DefaultWaveDetail;
    private float _ribbonThickness = (float)TopBarAnimationSettings.DefaultRibbonThickness;
    private float _layerSpacing = (float)TopBarAnimationSettings.DefaultLayerSpacing;
    private float _shadowStrength = (float)TopBarAnimationSettings.DefaultShadowStrength;
    private float _edgeFadeWidth = (float)TopBarAnimationSettings.DefaultEdgeFadeWidth;
    private float _edgeFadeStrength = (float)TopBarAnimationSettings.DefaultEdgeFadeStrength;
    private float _parallaxStrength = (float)TopBarAnimationSettings.DefaultParallaxStrength;
    private float _parallaxSpeed = (float)TopBarAnimationSettings.DefaultParallaxSpeed;
    private float _sheenStrength = (float)TopBarAnimationSettings.DefaultSheenStrength;
    private float _sheenWidth = (float)TopBarAnimationSettings.DefaultSheenWidth;
    private float _sheenSpeed = (float)TopBarAnimationSettings.DefaultSheenSpeed;
    private float _sheenFrequency = (float)TopBarAnimationSettings.DefaultSheenFrequency;

    private float[] _backgroundColor = [22f / 255f, 22f / 255f, 26f / 255f];
    private float[] _palette0 = [72f / 255f, 40f / 255f, 112f / 255f];
    private float[] _palette1 = [96f / 255f, 52f / 255f, 148f / 255f];
    private float[] _palette2 = [122f / 255f, 63f / 255f, 180f / 255f];
    private float[] _palette3 = [149f / 255f, 78f / 255f, 210f / 255f];
    private float[] _palette4 = [178f / 255f, 106f / 255f, 232f / 255f];

    private const string Sksl = @"uniform vec2 u_resolution;
uniform float u_time;
uniform vec3 u_background_color;
uniform vec3 u_palette_0;
uniform vec3 u_palette_1;
uniform vec3 u_palette_2;
uniform vec3 u_palette_3;
uniform vec3 u_palette_4;
uniform float u_ribbon_count;
uniform float u_edge_glow_strength;
uniform float u_animation_speed;
uniform float u_wave_amplitude;
uniform float u_wave_frequency;
uniform float u_wave_detail;
uniform float u_ribbon_thickness;
uniform float u_layer_spacing;
uniform float u_shadow_strength;
uniform float u_edge_fade_width;
uniform float u_edge_fade_strength;
uniform float u_parallax_strength;
uniform float u_parallax_speed;
uniform float u_sheen_strength;
uniform float u_sheen_width;
uniform float u_sheen_speed;
uniform float u_sheen_frequency;

const int MAX_LINE_COUNT = 8;

const float RIBBON_COLOR_MIX = 0.72;

vec3 paletteColor(float index) {
    vec3 accent = u_palette_4;
    vec3 purple = u_palette_0;

    if (index < 0.5) {
        purple = u_palette_0;
    } else if (index < 1.5) {
        purple = u_palette_1;
    } else if (index < 2.5) {
        purple = u_palette_2;
    } else if (index < 3.5) {
        purple = u_palette_3;
    }

    vec3 themedPurple = mix(purple, accent, 0.18);
    return mix(u_background_color, themedPurple, RIBBON_COLOR_MIX);
}

vec4 main(vec2 fragCoord) {
    vec2 uv = fragCoord / u_resolution.xy;
    float aspect = u_resolution.x / max(u_resolution.y, 0.0001);
    uv.x *= aspect;

    float t = u_time * u_animation_speed;
    vec3 color = u_background_color;
    float ribbonCount = clamp(floor(u_ribbon_count + 0.5), 1.0, float(MAX_LINE_COUNT));
    float nearestEdgeDistance = 1e6;
    float insideAnyRibbon = 0.0;

    for (int lineIndex = 0; lineIndex < MAX_LINE_COUNT; ++lineIndex) {
        float i = float(lineIndex);
        if (i >= ribbonCount) {
            continue;
        }

        float layerRatio = (ribbonCount - i) / ribbonCount;
        float layerX = uv.x + u_parallax_strength * i * sin(u_time * u_parallax_speed + i);

        float line = 0.5
            + u_wave_amplitude
            * sin(3.0 * t + u_wave_frequency * layerX + 0.3 * i)
            * sin(u_wave_detail * t + layerX);

        float width = u_ribbon_thickness
            * (0.14 + 0.12 * sin(1.5 * t + sin(0.5 * t) * 1.5 * layerX + i) * sin(0.5 * t + 0.5 * layerX));

        float spacing = u_layer_spacing * sin(1.0 * t + u_wave_frequency * layerX) * layerRatio;
        float dist = abs(uv.y - line + spacing) - width * layerRatio * 0.5;
        nearestEdgeDistance = min(nearestEdgeDistance, abs(dist));
        float shadowDrop = u_shadow_strength / (abs(spacing) + 0.1);

        if (dist > 0.0) {
            float shadowMix = mix(0.75, 1.0, 1.0 - exp(-shadowDrop * dist));
            color *= vec3(shadowMix);
        } else {
            insideAnyRibbon = 1.0;
            color = paletteColor(i);
            float edgeGlow = 1.0 - smoothstep(0.0, width * 0.35, -dist);
            color = mix(color, u_palette_4, edgeGlow * u_edge_glow_strength);

            float sheenPhase = fract(layerX * u_sheen_frequency - u_time * u_sheen_speed + i * 0.17);
            float sheen = smoothstep(0.5 + u_sheen_width, 0.5, sheenPhase)
                * smoothstep(0.5 - u_sheen_width, 0.5, sheenPhase);
            color += u_palette_4 * sheen * u_sheen_strength;
        }
    }

    if (insideAnyRibbon > 0.5) {
        float fade = smoothstep(0.0, max(u_edge_fade_width, 0.0001), nearestEdgeDistance);
        float keep = mix(1.0, fade, u_edge_fade_strength);
        color = mix(u_background_color, color, keep);
    }


    return vec4(color, 1.0);
}";

    /// <summary>
    /// Initializes a new instance of the <see cref="RibbonBackground"/> class.
    /// </summary>
    public RibbonBackground()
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
        if (_pattern != TopBarAnimationPattern.Ribbon)
        {
            return;
        }

        UpdateThemeColorsIfNeeded();

        var rect = new Rect(Bounds.Size);
        context.Custom(new RibbonOp(
            rect,
            _effect,
            (float)_clock.Elapsed.TotalSeconds,
            _backgroundColor,
            _palette0,
            _palette1,
            _palette2,
            _palette3,
            _palette4,
            _ribbonCount,
            _edgeGlowStrength,
            _animationSpeed,
            _waveAmplitude,
            _waveFrequency,
            _waveDetail,
            _ribbonThickness,
            _layerSpacing,
            _shadowStrength,
            _edgeFadeWidth,
            _edgeFadeStrength,
            _parallaxStrength,
            _parallaxSpeed,
            _sheenStrength,
            _sheenWidth,
            _sheenSpeed,
            _sheenFrequency));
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
        _ribbonCount = Math.Clamp(
            settings.RibbonCount,
            TopBarAnimationSettings.MinRibbonCount,
            TopBarAnimationSettings.MaxRibbonCount);
        _edgeGlowStrength = (float)Math.Clamp(
            settings.EdgeGlowStrength,
            TopBarAnimationSettings.MinEdgeGlowStrength,
            TopBarAnimationSettings.MaxEdgeGlowStrength);
        _animationSpeed = (float)Math.Clamp(settings.AnimationSpeed, TopBarAnimationSettings.MinAnimationSpeed, TopBarAnimationSettings.MaxAnimationSpeed);
        _waveAmplitude = (float)Math.Clamp(settings.WaveAmplitude, TopBarAnimationSettings.MinWaveAmplitude, TopBarAnimationSettings.MaxWaveAmplitude);
        _waveFrequency = (float)Math.Clamp(settings.WaveFrequency, TopBarAnimationSettings.MinWaveFrequency, TopBarAnimationSettings.MaxWaveFrequency);
        _waveDetail = (float)Math.Clamp(settings.WaveDetail, TopBarAnimationSettings.MinWaveDetail, TopBarAnimationSettings.MaxWaveDetail);
        _ribbonThickness = (float)Math.Clamp(settings.RibbonThickness, TopBarAnimationSettings.MinRibbonThickness, TopBarAnimationSettings.MaxRibbonThickness);
        _layerSpacing = (float)Math.Clamp(settings.LayerSpacing, TopBarAnimationSettings.MinLayerSpacing, TopBarAnimationSettings.MaxLayerSpacing);
        _shadowStrength = (float)Math.Clamp(settings.ShadowStrength, TopBarAnimationSettings.MinShadowStrength, TopBarAnimationSettings.MaxShadowStrength);
        _edgeFadeWidth = (float)Math.Clamp(settings.EdgeFadeWidth, TopBarAnimationSettings.MinEdgeFadeWidth, TopBarAnimationSettings.MaxEdgeFadeWidth);
        _edgeFadeStrength = (float)Math.Clamp(settings.EdgeFadeStrength, TopBarAnimationSettings.MinEdgeFadeStrength, TopBarAnimationSettings.MaxEdgeFadeStrength);
        _parallaxStrength = (float)Math.Clamp(settings.ParallaxStrength, TopBarAnimationSettings.MinParallaxStrength, TopBarAnimationSettings.MaxParallaxStrength);
        _parallaxSpeed = (float)Math.Clamp(settings.ParallaxSpeed, TopBarAnimationSettings.MinParallaxSpeed, TopBarAnimationSettings.MaxParallaxSpeed);
        _sheenStrength = (float)Math.Clamp(settings.SheenStrength, TopBarAnimationSettings.MinSheenStrength, TopBarAnimationSettings.MaxSheenStrength);
        _sheenWidth = (float)Math.Clamp(settings.SheenWidth, TopBarAnimationSettings.MinSheenWidth, TopBarAnimationSettings.MaxSheenWidth);
        _sheenSpeed = (float)Math.Clamp(settings.SheenSpeed, TopBarAnimationSettings.MinSheenSpeed, TopBarAnimationSettings.MaxSheenSpeed);
        _sheenFrequency = (float)Math.Clamp(settings.SheenFrequency, TopBarAnimationSettings.MinSheenFrequency, TopBarAnimationSettings.MaxSheenFrequency);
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
        if (_isAttachedToVisualTree && _isApplicationActive && _pattern == TopBarAnimationPattern.Ribbon)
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
        _palette0 = ToUniform(ResolveRibbonColor(
            RibbonPalette0ColorKey,
            Color.FromArgb(255, 72, 40, 112)));
        _palette1 = ToUniform(ResolveRibbonColor(
            RibbonPalette1ColorKey,
            Color.FromArgb(255, 96, 52, 148)));
        _palette2 = ToUniform(ResolveRibbonColor(
            RibbonPalette2ColorKey,
            Color.FromArgb(255, 122, 63, 180)));
        _palette3 = ToUniform(ResolveRibbonColor(
            RibbonPalette3ColorKey,
            Color.FromArgb(255, 149, 78, 210)));
        _palette4 = ToUniform(ResolveRibbonColor(
            RibbonPalette4ColorKey,
            Color.FromArgb(255, 178, 106, 232)));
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

    private sealed class RibbonOp : ICustomDrawOperation
    {
        private readonly Rect _rect;
        private readonly SKRuntimeEffect _effect;
        private readonly float _time;
        private readonly float[] _backgroundColor;
        private readonly float[] _palette0;
        private readonly float[] _palette1;
        private readonly float[] _palette2;
        private readonly float[] _palette3;
        private readonly float[] _palette4;
        private readonly int _ribbonCount;
        private readonly float _edgeGlowStrength;
        private readonly float _animationSpeed;
        private readonly float _waveAmplitude;
        private readonly float _waveFrequency;
        private readonly float _waveDetail;
        private readonly float _ribbonThickness;
        private readonly float _layerSpacing;
        private readonly float _shadowStrength;
        private readonly float _edgeFadeWidth;
        private readonly float _edgeFadeStrength;
        private readonly float _parallaxStrength;
        private readonly float _parallaxSpeed;
        private readonly float _sheenStrength;
        private readonly float _sheenWidth;
        private readonly float _sheenSpeed;
        private readonly float _sheenFrequency;

        public RibbonOp(
            Rect rect,
            SKRuntimeEffect effect,
            float time,
            float[] backgroundColor,
            float[] palette0,
            float[] palette1,
            float[] palette2,
            float[] palette3,
            float[] palette4,
            int ribbonCount,
            float edgeGlowStrength,
            float animationSpeed,
            float waveAmplitude,
            float waveFrequency,
            float waveDetail,
            float ribbonThickness,
            float layerSpacing,
            float shadowStrength,
            float edgeFadeWidth,
            float edgeFadeStrength,
            float parallaxStrength,
            float parallaxSpeed,
            float sheenStrength,
            float sheenWidth,
            float sheenSpeed,
            float sheenFrequency)
        {
            _rect = rect;
            _effect = effect;
            _time = time;
            _backgroundColor = backgroundColor;
            _palette0 = palette0;
            _palette1 = palette1;
            _palette2 = palette2;
            _palette3 = palette3;
            _palette4 = palette4;
            _ribbonCount = ribbonCount;
            _edgeGlowStrength = edgeGlowStrength;
            _animationSpeed = animationSpeed;
            _waveAmplitude = waveAmplitude;
            _waveFrequency = waveFrequency;
            _waveDetail = waveDetail;
            _ribbonThickness = ribbonThickness;
            _layerSpacing = layerSpacing;
            _shadowStrength = shadowStrength;
            _edgeFadeWidth = edgeFadeWidth;
            _edgeFadeStrength = edgeFadeStrength;
            _parallaxStrength = parallaxStrength;
            _parallaxSpeed = parallaxSpeed;
            _sheenStrength = sheenStrength;
            _sheenWidth = sheenWidth;
            _sheenSpeed = sheenSpeed;
            _sheenFrequency = sheenFrequency;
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
            uniforms["u_palette_0"] = _palette0;
            uniforms["u_palette_1"] = _palette1;
            uniforms["u_palette_2"] = _palette2;
            uniforms["u_palette_3"] = _palette3;
            uniforms["u_palette_4"] = _palette4;
            uniforms["u_ribbon_count"] = (float)_ribbonCount;
            uniforms["u_edge_glow_strength"] = _edgeGlowStrength;
            uniforms["u_animation_speed"] = _animationSpeed;
            uniforms["u_wave_amplitude"] = _waveAmplitude;
            uniforms["u_wave_frequency"] = _waveFrequency;
            uniforms["u_wave_detail"] = _waveDetail;
            uniforms["u_ribbon_thickness"] = _ribbonThickness;
            uniforms["u_layer_spacing"] = _layerSpacing;
            uniforms["u_shadow_strength"] = _shadowStrength;
            uniforms["u_edge_fade_width"] = _edgeFadeWidth;
            uniforms["u_edge_fade_strength"] = _edgeFadeStrength;
            uniforms["u_parallax_strength"] = _parallaxStrength;
            uniforms["u_parallax_speed"] = _parallaxSpeed;
            uniforms["u_sheen_strength"] = _sheenStrength;
            uniforms["u_sheen_width"] = _sheenWidth;
            uniforms["u_sheen_speed"] = _sheenSpeed;
            uniforms["u_sheen_frequency"] = _sheenFrequency;

            using var shader = _effect.ToShader(uniforms);
            using var paint = new SKPaint { Shader = shader };
            canvas.DrawRect(0, 0, (float)_rect.Width, (float)_rect.Height, paint);
            canvas.Restore();
        }
    }
}
