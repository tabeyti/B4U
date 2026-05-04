using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using SkiaSharp;
using System;
using System.Diagnostics;

namespace B4U.Controls;

/// <summary>
/// Renders a muted animated ribbon background using a Skia runtime shader.
/// </summary>
public class RibbonBackground : Control
{
    private const string RibbonBackgroundColorKey = "RibbonBackgroundColor";
    private const string RibbonPalette0ColorKey = "RibbonPalette0Color";
    private const string RibbonPalette1ColorKey = "RibbonPalette1Color";
    private const string RibbonPalette2ColorKey = "RibbonPalette2Color";
    private const string RibbonPalette3ColorKey = "RibbonPalette3Color";
    private const string RibbonPalette4ColorKey = "RibbonPalette4Color";

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer;
    private readonly SKRuntimeEffect _effect;
    private ThemeVariant? _lastThemeVariant;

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

const int LINE_COUNT = 5;

const float TIME_SCALE = 0.08;
const float WAVE_AMPLITUDE = 0.22;
const float WAVE_FREQUENCY = 1.6;
const float WAVE_DETAIL = 2.4;
const float RIBBON_THICKNESS = 0.78;
const float LAYER_SPACING_STRENGTH = 0.22;
const float SHADOW_STRENGTH = 16.0;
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

    float t = u_time * TIME_SCALE;
    vec3 color = u_background_color;

    for (int lineIndex = 0; lineIndex < LINE_COUNT; ++lineIndex) {
        float i = float(lineIndex);
        float layerRatio = (float(LINE_COUNT) - i) / float(LINE_COUNT);

        float line = 0.5
            + WAVE_AMPLITUDE
            * sin(3.0 * t + WAVE_FREQUENCY * uv.x + 0.3 * i)
            * sin(WAVE_DETAIL * t + uv.x);

        float width = RIBBON_THICKNESS
            * (0.14 + 0.12 * sin(1.5 * t + sin(0.5 * t) * 1.5 * uv.x + i) * sin(0.5 * t + 0.5 * uv.x));

        float spacing = LAYER_SPACING_STRENGTH * sin(1.0 * t + WAVE_FREQUENCY * uv.x) * layerRatio;
        float dist = abs(uv.y - line + spacing) - width * layerRatio * 0.5;
        float shadowDrop = SHADOW_STRENGTH / (abs(spacing) + 0.1);

        if (dist > 0.0) {
            float shadowMix = mix(0.75, 1.0, 1.0 - exp(-shadowDrop * dist));
            color *= vec3(shadowMix);
        } else {
            color = paletteColor(i);
        }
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
        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_timer.IsEnabled)
        {
            _timer.Stop();
        }
    }

    public override void Render(DrawingContext context)
    {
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
            _palette4));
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

        public RibbonOp(
            Rect rect,
            SKRuntimeEffect effect,
            float time,
            float[] backgroundColor,
            float[] palette0,
            float[] palette1,
            float[] palette2,
            float[] palette3,
            float[] palette4)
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

            using var shader = _effect.ToShader(uniforms);
            using var paint = new SKPaint { Shader = shader };
            canvas.DrawRect(0, 0, (float)_rect.Width, (float)_rect.Height, paint);
            canvas.Restore();
        }
    }
}
