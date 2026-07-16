using System.Diagnostics;
using System;
using System.Collections.Generic;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Common;
using B4U.Shaders;
using B4U.Shaders.Runtime;
using ReactiveUI;
using SkiaSharp;
using Splat;

namespace B4U.Controls;

/// <summary>Renders generated production shaders through one shared Skia runtime host.</summary>
public sealed class RuntimeShaderBackground : Control
{
    private static readonly string[] PaletteColorKeys =
    [
        AppBrushKeys.SurfaceAppPrimaryPalette0,
        AppBrushKeys.SurfaceAppPrimaryPalette1,
        AppBrushKeys.SurfaceAppPrimaryPalette2,
        AppBrushKeys.SurfaceAppPrimaryPalette3,
        AppBrushKeys.SurfaceAppPrimaryPalette4
    ];

    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer;
    private EffectLifetime? _effect;
    private ShaderDefinition? _definition;
    private UniformBinding[] _uniformBindings = [];
    private Window? _animationWindow;
    private IDisposable? _settingsSubscription;
    private ThemeVariant? _lastThemeVariant;
    private bool _isAttached;
    private bool _isApplicationActive = true;
    private TopBarAnimationPattern _pattern;
    private float[] _backgroundColor = [22f / 255f, 22f / 255f, 26f / 255f];
    private float[][] _palette =
    [
        [72f / 255f, 40f / 255f, 112f / 255f],
        [96f / 255f, 52f / 255f, 148f / 255f],
        [122f / 255f, 63f / 255f, 180f / 255f],
        [149f / 255f, 78f / 255f, 210f / 255f],
        [178f / 255f, 106f / 255f, 232f / 255f]
    ];

    /// <summary>Initializes the shared runtime shader host.</summary>
    public RuntimeShaderBackground()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) => InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        SubscribeToWindowActivity();
        SubscribeToSettings();
        UpdateAnimationState();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _isAttached = false;
        UnsubscribeFromWindowActivity();
        StopAnimation();
        _settingsSubscription?.Dispose();
        _settingsSubscription = null;
        ReplaceEffect(null, null);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        EffectLifetime? effect = _effect;
        if (_definition is null || effect?.TryAcquire() != true) return;

        UpdateThemeColorsIfNeeded();
        context.Custom(new ShaderOperation(
            new Rect(Bounds.Size),
            effect,
            (float)_clock.Elapsed.TotalSeconds,
            _uniformBindings,
            _backgroundColor,
            _palette));
    }

    private void SubscribeToSettings()
    {
        if (_settingsSubscription is not null) return;
        TopBarAnimationSettings? settings = Locator.Current.GetService<UserSettings>()?.TopBarAnimation;
        if (settings is null) return;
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
        // Flow Canvas was a legacy embedded shader. Keep old settings readable,
        // but route that removed pattern to the generated ribbon shader.
        _pattern = settings.Pattern == TopBarAnimationPattern.FlowCanvas
            ? TopBarAnimationPattern.Ribbon
            : settings.Pattern;
        ShaderDefinition? nextDefinition = GeneratedShaderCatalog.GetDefinition(_pattern);
        if (!ReferenceEquals(nextDefinition, _definition))
        {
            EffectLifetime? nextEffect = null;
            if (nextDefinition is not null)
            {
                SKRuntimeEffect effect = SKRuntimeEffect.CreateShader(nextDefinition.Source, out string? errors)
                    ?? throw new InvalidOperationException($"SkSL compile error for {nextDefinition.DisplayName}: {errors}");
                nextEffect = new EffectLifetime(effect, DiscoverUniformNames(nextDefinition.Source));
            }
            ReplaceEffect(nextDefinition, nextEffect);
        }

        _uniformBindings = _definition is null ? [] : CreateUniformBindings(_definition, settings);
    }

    private void ReplaceEffect(ShaderDefinition? definition, EffectLifetime? effect)
    {
        EffectLifetime? previous = _effect;
        _definition = definition;
        _effect = effect;
        previous?.Release();
    }

    private static UniformBinding[] CreateUniformBindings(ShaderDefinition definition, TopBarAnimationSettings settings)
    {
        List<UniformBinding> bindings = new();
        IReadOnlyList<ShaderUniformDefinition> definitions = definition.Uniforms;
        for (int index = 0; index < definitions.Count;)
        {
            ShaderUniformDefinition first = definitions[index];
            if (first.ComponentCount == 1)
            {
                bindings.Add(new UniformBinding(first.UniformName,
                    (float)settings.GetShaderUniformValue(definition.Id, first)));
                index++;
                continue;
            }

            float[] components = new float[first.ComponentCount];
            int end = Math.Min(index + first.ComponentCount, definitions.Count);
            for (; index < end; index++)
            {
                ShaderUniformDefinition component = definitions[index];
                components[component.ComponentIndex] = (float)settings.GetShaderUniformValue(definition.Id, component);
            }
            bindings.Add(new UniformBinding(first.UniformName, components));
        }
        return bindings.ToArray();
    }

    private static HashSet<string> DiscoverUniformNames(string source)
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        int position = 0;
        const string marker = "uniform ";
        while ((position = source.IndexOf(marker, position, StringComparison.Ordinal)) >= 0)
        {
            int semicolon = source.IndexOf(';', position + marker.Length);
            if (semicolon < 0) break;
            string declaration = source.Substring(position + marker.Length, semicolon - position - marker.Length);
            int separator = declaration.LastIndexOf(' ');
            if (separator >= 0) names.Add(declaration[(separator + 1)..].Trim());
            position = semicolon + 1;
        }
        return names;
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
        if (_animationWindow is not null)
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
        if (_animationWindow is null) return;
        _isApplicationActive = ApplicationWindowActivity.HasActiveWindow(_animationWindow);
        UpdateAnimationState();
    });

    private void UpdateAnimationState()
    {
        if (_isAttached && _isApplicationActive && _definition is not null)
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
        _backgroundColor = ToUniform(ResolveColor(AppBrushKeys.SurfaceAppPrimary, Color.FromRgb(22, 22, 26)));
        for (int index = 0; index < PaletteColorKeys.Length; index++)
        {
            byte red = (byte)(72 + index * 26);
            byte green = (byte)(40 + index * 16);
            byte blue = (byte)Math.Min(255, 112 + index * 30);
            _palette[index] = ToUniform(ResolveColor(PaletteColorKeys[index], Color.FromRgb(red, green, blue)));
        }
    }

    private Color ResolveColor(string key, Color fallback)
    {
        IBrush brush = ThemeResourceResolver.ResolveBrush(key, new SolidColorBrush(fallback), ActualThemeVariant);
        return brush is ISolidColorBrush solid ? solid.Color : fallback;
    }

    private static float[] ToUniform(Color color) => [color.R / 255f, color.G / 255f, color.B / 255f];

    private sealed class ShaderOperation(
        Rect bounds,
        EffectLifetime lifetime,
        float time,
        UniformBinding[] bindings,
        float[] backgroundColor,
        float[][] palette) : ICustomDrawOperation
    {
        private bool _isDisposed;
        public Rect Bounds => bounds;
        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            lifetime.Release();
        }
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public bool HitTest(Point p) => false;
        public void Render(ImmediateDrawingContext context)
        {
            ISkiaSharpApiLeaseFeature? feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature is null || bounds.Width <= 0 || bounds.Height <= 0) return;
            using ISkiaSharpApiLease lease = feature.Lease();
            using SKRuntimeEffectUniforms uniforms = new(lifetime.Effect);
            SetIfPresent(uniforms, lifetime.UniformNames, "u_resolution", new[] { (float)bounds.Width, (float)bounds.Height });
            SetIfPresent(uniforms, lifetime.UniformNames, "iResolution", new[] { (float)bounds.Width, (float)bounds.Height, 1f });
            SetIfPresent(uniforms, lifetime.UniformNames, "u_time", time);
            SetIfPresent(uniforms, lifetime.UniformNames, "iTime", time);
            SetIfPresent(uniforms, lifetime.UniformNames, "u_mouse",
                new[] { (float)bounds.Width * 0.5f, (float)bounds.Height * 0.5f });
            SetIfPresent(uniforms, lifetime.UniformNames, "iMouse",
                new[] { (float)bounds.Width * 0.5f, (float)bounds.Height * 0.5f, 0f, 0f });
            SetIfPresent(uniforms, lifetime.UniformNames, "u_background_color", backgroundColor);
            SetIfPresent(uniforms, lifetime.UniformNames, "u_b4u_background_color", backgroundColor);
            SetIfPresent(uniforms, lifetime.UniformNames, "u_b4u_theme_luminance", RelativeLuminance(backgroundColor));
            SetIfPresent(uniforms, lifetime.UniformNames, "u_low_color", palette[0]);
            SetIfPresent(uniforms, lifetime.UniformNames, "u_mid_color", palette[2]);
            SetIfPresent(uniforms, lifetime.UniformNames, "u_high_color", palette[4]);
            for (int index = 0; index < palette.Length; index++)
            {
                SetIfPresent(uniforms, lifetime.UniformNames, "u_palette_" + index, palette[index]);
                SetIfPresent(uniforms, lifetime.UniformNames, "u_b4u_palette_" + index, palette[index]);
            }
            foreach (UniformBinding binding in bindings)
            {
                if (binding.VectorValue is not null)
                    SetIfPresent(uniforms, lifetime.UniformNames, binding.Name, binding.VectorValue);
                else
                    SetIfPresent(uniforms, lifetime.UniformNames, binding.Name, binding.ScalarValue);
            }

            using SKShader shader = lifetime.Effect.ToShader(uniforms);
            using SKPaint paint = new() { Shader = shader };
            lease.SkCanvas.DrawRect(0, 0, (float)bounds.Width, (float)bounds.Height, paint);
        }

        private static void SetIfPresent(SKRuntimeEffectUniforms uniforms, HashSet<string> names,
            string name, SKRuntimeEffectUniform value)
        {
            if (names.Contains(name)) uniforms[name] = value;
        }

        private static float RelativeLuminance(float[] color) =>
            color[0] * 0.2126f + color[1] * 0.7152f + color[2] * 0.0722f;
    }

    private sealed class UniformBinding
    {
        public UniformBinding(string name, float value)
        {
            Name = name;
            ScalarValue = value;
        }

        public UniformBinding(string name, float[] value)
        {
            Name = name;
            VectorValue = value;
        }

        public string Name { get; }
        public float ScalarValue { get; }
        public float[]? VectorValue { get; }
    }

    private sealed class EffectLifetime(SKRuntimeEffect effect, HashSet<string> uniformNames)
    {
        private int _referenceCount = 1;
        public SKRuntimeEffect Effect { get; } = effect;
        public HashSet<string> UniformNames { get; } = uniformNames;

        public bool TryAcquire()
        {
            int count = Volatile.Read(ref _referenceCount);
            while (count > 0)
            {
                int observed = Interlocked.CompareExchange(ref _referenceCount, count + 1, count);
                if (observed == count) return true;
                count = observed;
            }
            return false;
        }

        public void Release()
        {
            if (Interlocked.Decrement(ref _referenceCount) == 0) Effect.Dispose();
        }
    }
}
