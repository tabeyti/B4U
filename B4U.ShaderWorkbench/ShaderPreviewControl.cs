using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using SkiaSharp;
using System.Diagnostics;

namespace B4U.ShaderWorkbench;

/// <summary>Renders live SkSL using the same Avalonia/Skia path as B4U's top bar.</summary>
public sealed class ShaderPreviewControl : Control
{
    public static readonly StyledProperty<string> SourceProperty = AvaloniaProperty.Register<ShaderPreviewControl, string>(nameof(Source), string.Empty);
    public static readonly StyledProperty<IReadOnlyList<ShaderUniformViewModel>?> UniformsProperty = AvaloniaProperty.Register<ShaderPreviewControl, IReadOnlyList<ShaderUniformViewModel>?>(nameof(Uniforms));
    public static readonly DirectProperty<ShaderPreviewControl, string> ErrorProperty = AvaloniaProperty.RegisterDirect<ShaderPreviewControl, string>(nameof(Error), o => o.Error);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _compileTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private bool _isAttached;
    private string _pendingSource = string.Empty;
    private EffectLifetime? _effect;
    private ThemeVariant? _paletteTheme;
    private float[] _backgroundColor = [22f / 255f, 22f / 255f, 26f / 255f];
    private float[][] _palette =
    [
        [72f / 255f, 40f / 255f, 112f / 255f],
        [96f / 255f, 52f / 255f, 148f / 255f],
        [122f / 255f, 63f / 255f, 180f / 255f],
        [149f / 255f, 78f / 255f, 210f / 255f],
        [178f / 255f, 106f / 255f, 232f / 255f]
    ];
    private string _error = "Waiting for shader";

    public ShaderPreviewControl()
    {
        _timer.Tick += (_, _) => InvalidateVisual();
        _compileTimer.Tick += (_, _) =>
        {
            _compileTimer.Stop();
            Compile(_pendingSource);
        };
        this.GetObservable(SourceProperty).Subscribe(QueueCompile);
        this.GetObservable(IsVisibleProperty).Subscribe(_ => UpdateTimer());
    }

    public string Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public IReadOnlyList<ShaderUniformViewModel>? Uniforms { get => GetValue(UniformsProperty); set => SetValue(UniformsProperty, value); }
    public string Error { get => _error; private set => SetAndRaise(ErrorProperty, ref _error, value); }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _isAttached = true; UpdateTimer(); }
    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e) { _isAttached = false; _timer.Stop(); _compileTimer.Stop(); base.OnDetachedFromVisualTree(e); }

    private void UpdateTimer()
    {
        if (_isAttached && IsVisible)
        {
            _timer.Start();
            QueueCompile(Source);
        }
        else
        {
            _timer.Stop();
            _compileTimer.Stop();
        }
    }

    private void QueueCompile(string source)
    {
        _pendingSource = source;
        if (!_isAttached || !IsVisible) return;
        _compileTimer.Stop();
        _compileTimer.Start();
    }

    public override void Render(DrawingContext context)
    {
        UpdateThemePalette();
        Rect rect = new(Bounds.Size);
        context.FillRectangle(new SolidColorBrush(Color.FromRgb(22, 22, 26)), rect);
        EffectLifetime? effect = _effect;
        if (effect?.TryAcquire() == true) context.Custom(new ShaderOperation(rect, effect, (float)_clock.Elapsed.TotalSeconds, Uniforms, _backgroundColor, _palette));
    }

    private void UpdateThemePalette()
    {
        ThemeVariant? theme = ActualThemeVariant;
        if (Equals(theme, _paletteTheme)) return;
        _paletteTheme = theme;
        _backgroundColor = ResolveColor("AppBrush.Surface.AppPrimary", Color.FromRgb(22, 22, 26));
        for (int index = 0; index < _palette.Length; index++)
        {
            _palette[index] = ResolveColor($"AppBrush.Surface.AppPrimary.Palette{index}", Color.FromRgb((byte)(72 + index * 26), (byte)(40 + index * 16), (byte)(112 + index * 30)));
        }
    }

    private float[] ResolveColor(string key, Color fallback)
    {
        object? resource = null;
        if (!this.TryFindResource(key, ActualThemeVariant, out resource)) return ToUniform(fallback);
        Color color = resource switch { Color value => value, ISolidColorBrush brush => brush.Color, _ => fallback };
        return ToUniform(color);
    }

    private static float[] ToUniform(Color color) => [color.R / 255f, color.G / 255f, color.B / 255f];

    private void Compile(string source)
    {
        EffectLifetime? previousEffect = _effect;
        string? errors = null;
        string adaptedSource = string.IsNullOrWhiteSpace(source) ? string.Empty : ShaderSourceAdapter.ToSkSl(source);
        SKRuntimeEffect? compiledEffect = string.IsNullOrWhiteSpace(adaptedSource) ? null : SKRuntimeEffect.CreateShader(adaptedSource, out errors);
        _effect = compiledEffect is null ? null : new EffectLifetime(compiledEffect, ShaderSourceAdapter.DiscoverUniformNames(adaptedSource));
        previousEffect?.Release();
        Error = _effect is null ? SummarizeError(errors) : "Compiled · live at 60 fps";
        InvalidateVisual();
    }

    private static string SummarizeError(string? errors)
    {
        if (string.IsNullOrWhiteSpace(errors)) return "No shader source";
        string firstLine = errors.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
        int errorCount = errors.Split("error:", StringSplitOptions.None).Length - 1;
        return errorCount > 1 ? $"{firstLine} · {errorCount} errors" : firstLine;
    }

    private sealed class ShaderOperation(Rect bounds, EffectLifetime effectLifetime, float time, IReadOnlyList<ShaderUniformViewModel>? values, float[] backgroundColor, float[][] palette) : ICustomDrawOperation
    {
        private bool _isDisposed;
        public Rect Bounds => bounds;
        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            effectLifetime.Release();
        }
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public bool HitTest(Point p) => false;
        public void Render(ImmediateDrawingContext context)
        {
            SKRuntimeEffect effect = effectLifetime.Effect;
            ISkiaSharpApiLeaseFeature? feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature is null || bounds.Width <= 0 || bounds.Height <= 0) return;
            using ISkiaSharpApiLease lease = feature.Lease();
            using SKRuntimeEffectUniforms uniforms = new(effect);
            IReadOnlySet<string> uniformNames = effectLifetime.UniformNames;
            SetIfPresent(uniforms, uniformNames, "u_resolution", new[] { (float)bounds.Width, (float)bounds.Height });
            SetIfPresent(uniforms, uniformNames, "iResolution", new[] { (float)bounds.Width, (float)bounds.Height, 1f });
            SetIfPresent(uniforms, uniformNames, "u_time", time);
            SetIfPresent(uniforms, uniformNames, "iTime", time);
            SetIfPresent(uniforms, uniformNames, "u_mouse", new[] { (float)bounds.Width * 0.5f, (float)bounds.Height * 0.5f });
            if (values is not null)
            {
                for (int valueIndex = 0; valueIndex < values.Count;)
                {
                    ShaderUniformViewModel first = values[valueIndex];
                    if (first.ComponentCount == 1)
                    {
                        SetIfPresent(uniforms, uniformNames, first.UniformName, (float)first.Value);
                        valueIndex++;
                        continue;
                    }
                    float[] components = new float[first.ComponentCount];
                    int componentEnd = Math.Min(valueIndex + first.ComponentCount, values.Count);
                    for (; valueIndex < componentEnd; valueIndex++)
                    {
                        ShaderUniformViewModel component = values[valueIndex];
                        components[component.ComponentIndex] = (float)component.Value;
                    }
                    if (first.UniformName == "u_eth_color_tint")
                    {
                        for (int index = 0; index < Math.Min(components.Length, palette[4].Length); index++) components[index] *= palette[4][index];
                    }
                    SetIfPresent(uniforms, uniformNames, first.UniformName, components);
                }
            }
            SetIfPresent(uniforms, uniformNames, "u_b4u_background_color", backgroundColor);
            SetIfPresent(uniforms, uniformNames, "u_background_color", backgroundColor);
            SetIfPresent(uniforms, uniformNames, "u_low_color", palette[0]);
            SetIfPresent(uniforms, uniformNames, "u_mid_color", palette[2]);
            SetIfPresent(uniforms, uniformNames, "u_high_color", palette[4]);
            SetIfPresent(uniforms, uniformNames, "u_flip_smoke_color", palette[0]);
            SetIfPresent(uniforms, uniformNames, "u_palette_0", palette[0]);
            SetIfPresent(uniforms, uniformNames, "u_palette_1", palette[1]);
            SetIfPresent(uniforms, uniformNames, "u_palette_2", palette[2]);
            SetIfPresent(uniforms, uniformNames, "u_palette_3", palette[3]);
            SetIfPresent(uniforms, uniformNames, "u_palette_4", palette[4]);
            SetIfPresent(uniforms, uniformNames, "u_b4u_palette_0", palette[0]);
            SetIfPresent(uniforms, uniformNames, "u_b4u_palette_1", palette[1]);
            SetIfPresent(uniforms, uniformNames, "u_b4u_palette_2", palette[2]);
            SetIfPresent(uniforms, uniformNames, "u_b4u_palette_3", palette[3]);
            SetIfPresent(uniforms, uniformNames, "u_b4u_palette_4", palette[4]);
            using SKShader shader = effect.ToShader(uniforms);
            using SKPaint paint = new() { Shader = shader };
            lease.SkCanvas.DrawRect(0, 0, (float)bounds.Width, (float)bounds.Height, paint);
        }
        private static void SetIfPresent(SKRuntimeEffectUniforms uniforms, IReadOnlySet<string> uniformNames, string name, SKRuntimeEffectUniform value)
        {
            if (uniformNames.Contains(name)) uniforms[name] = value;
        }
    }

    private sealed class EffectLifetime(SKRuntimeEffect effect, IReadOnlySet<string> uniformNames)
    {
        private int _referenceCount = 1;
        public SKRuntimeEffect Effect { get; } = effect;
        public IReadOnlySet<string> UniformNames { get; } = uniformNames;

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
