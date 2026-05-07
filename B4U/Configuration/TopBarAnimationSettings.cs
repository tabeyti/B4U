using B4U.ViewModels;
using ReactiveUI.SourceGenerators;

namespace B4U.Configuration;

/// <summary>
/// Global settings for animated top-bar backgrounds.
/// </summary>
public partial class TopBarAnimationSettings : ViewModelBase
{
    /// <summary>
    /// Default number of ribbon layers rendered by the ribbon animation.
    /// </summary>
    public const int DefaultRibbonCount = 5;

    /// <summary>
    /// Minimum number of ribbon layers rendered by the ribbon animation.
    /// </summary>
    public const int MinRibbonCount = 1;

    /// <summary>
    /// Maximum number of ribbon layers rendered by the ribbon animation.
    /// </summary>
    public const int MaxRibbonCount = 8;

    /// <summary>
    /// Default ribbon edge glow strength.
    /// </summary>
    public const double DefaultEdgeGlowStrength = 0.08;

    /// <summary>
    /// Minimum ribbon edge glow strength.
    /// </summary>
    public const double MinEdgeGlowStrength = 0.0;

    /// <summary>
    /// Maximum ribbon edge glow strength.
    /// </summary>
    public const double MaxEdgeGlowStrength = 0.35;

    /// <summary>
    /// Default speed multiplier for the ribbon animation.
    /// </summary>
    public const double DefaultAnimationSpeed = 0.08;

    /// <summary>
    /// Minimum speed multiplier for the ribbon animation.
    /// </summary>
    public const double MinAnimationSpeed = 0.0;

    /// <summary>
    /// Maximum speed multiplier for the ribbon animation.
    /// </summary>
    public const double MaxAnimationSpeed = 0.2;

    /// <summary>
    /// Default vertical travel range for ribbon waves.
    /// </summary>
    public const double DefaultWaveAmplitude = 0.22;

    /// <summary>
    /// Minimum vertical travel range for ribbon waves.
    /// </summary>
    public const double MinWaveAmplitude = 0.04;

    /// <summary>
    /// Maximum vertical travel range for ribbon waves.
    /// </summary>
    public const double MaxWaveAmplitude = 0.38;

    /// <summary>
    /// Default horizontal wave repetition.
    /// </summary>
    public const double DefaultWaveFrequency = 1.6;

    /// <summary>
    /// Minimum horizontal wave repetition.
    /// </summary>
    public const double MinWaveFrequency = 0.4;

    /// <summary>
    /// Maximum horizontal wave repetition.
    /// </summary>
    public const double MaxWaveFrequency = 3.2;

    /// <summary>
    /// Default secondary wave detail.
    /// </summary>
    public const double DefaultWaveDetail = 2.4;

    /// <summary>
    /// Minimum secondary wave detail.
    /// </summary>
    public const double MinWaveDetail = 0.6;

    /// <summary>
    /// Maximum secondary wave detail.
    /// </summary>
    public const double MaxWaveDetail = 4.0;

    /// <summary>
    /// Default base thickness for ribbon bands.
    /// </summary>
    public const double DefaultRibbonThickness = 0.78;

    /// <summary>
    /// Minimum base thickness for ribbon bands.
    /// </summary>
    public const double MinRibbonThickness = 0.25;

    /// <summary>
    /// Maximum base thickness for ribbon bands.
    /// </summary>
    public const double MaxRibbonThickness = 1.25;

    /// <summary>
    /// Default separation strength between ribbon layers.
    /// </summary>
    public const double DefaultLayerSpacing = 0.22;

    /// <summary>
    /// Minimum separation strength between ribbon layers.
    /// </summary>
    public const double MinLayerSpacing = 0.0;

    /// <summary>
    /// Maximum separation strength between ribbon layers.
    /// </summary>
    public const double MaxLayerSpacing = 0.45;

    /// <summary>
    /// Default shadow strength around ribbon edges.
    /// </summary>
    public const double DefaultShadowStrength = 16.0;

    /// <summary>
    /// Minimum shadow strength around ribbon edges.
    /// </summary>
    public const double MinShadowStrength = 4.0;

    /// <summary>
    /// Maximum shadow strength around ribbon edges.
    /// </summary>
    public const double MaxShadowStrength = 28.0;

    /// <summary>
    /// Default cumulative ribbon edge fade width.
    /// </summary>
    public const double DefaultEdgeFadeWidth = 0.08;

    /// <summary>
    /// Minimum cumulative ribbon edge fade width.
    /// </summary>
    public const double MinEdgeFadeWidth = 0.0;

    /// <summary>
    /// Maximum cumulative ribbon edge fade width.
    /// </summary>
    public const double MaxEdgeFadeWidth = 0.30;

    /// <summary>
    /// Default cumulative ribbon edge fade strength.
    /// </summary>
    public const double DefaultEdgeFadeStrength = 0.45;

    /// <summary>
    /// Minimum cumulative ribbon edge fade strength.
    /// </summary>
    public const double MinEdgeFadeStrength = 0.0;

    /// <summary>
    /// Maximum cumulative ribbon edge fade strength.
    /// </summary>
    public const double MaxEdgeFadeStrength = 1.0;

    /// <summary>
    /// Default per-layer parallax offset strength.
    /// </summary>
    public const double DefaultParallaxStrength = 0.02;

    /// <summary>
    /// Minimum per-layer parallax offset strength.
    /// </summary>
    public const double MinParallaxStrength = 0.0;

    /// <summary>
    /// Maximum per-layer parallax offset strength.
    /// </summary>
    public const double MaxParallaxStrength = 0.08;

    /// <summary>
    /// Default per-layer parallax drift speed.
    /// </summary>
    public const double DefaultParallaxSpeed = 0.2;

    /// <summary>
    /// Minimum per-layer parallax drift speed.
    /// </summary>
    public const double MinParallaxSpeed = 0.0;

    /// <summary>
    /// Maximum per-layer parallax drift speed.
    /// </summary>
    public const double MaxParallaxSpeed = 1.0;

    /// <summary>
    /// Default sweeping sheen strength.
    /// </summary>
    public const double DefaultSheenStrength = 0.25;

    /// <summary>
    /// Minimum sweeping sheen strength.
    /// </summary>
    public const double MinSheenStrength = 0.0;

    /// <summary>
    /// Maximum sweeping sheen strength.
    /// </summary>
    public const double MaxSheenStrength = 1.0;

    /// <summary>
    /// Default sweeping sheen band width.
    /// </summary>
    public const double DefaultSheenWidth = 0.04;

    /// <summary>
    /// Minimum sweeping sheen band width.
    /// </summary>
    public const double MinSheenWidth = 0.01;

    /// <summary>
    /// Maximum sweeping sheen band width.
    /// </summary>
    public const double MaxSheenWidth = 0.2;

    /// <summary>
    /// Default sweeping sheen speed.
    /// </summary>
    public const double DefaultSheenSpeed = 0.1;

    /// <summary>
    /// Minimum sweeping sheen speed.
    /// </summary>
    public const double MinSheenSpeed = 0.0;

    /// <summary>
    /// Maximum sweeping sheen speed.
    /// </summary>
    public const double MaxSheenSpeed = 1.0;

    /// <summary>
    /// Default horizontal sheen repetition.
    /// </summary>
    public const double DefaultSheenFrequency = 0.3;

    /// <summary>
    /// Minimum horizontal sheen repetition.
    /// </summary>
    public const double MinSheenFrequency = 0.0;

    /// <summary>
    /// Maximum horizontal sheen repetition.
    /// </summary>
    public const double MaxSheenFrequency = 1.0;

    /// <summary>
    /// Number of ribbon layers rendered by the current top-bar animation.
    /// </summary>
    [Reactive] private int _ribbonCount = DefaultRibbonCount;

    /// <summary>
    /// Intensity of the inexpensive edge highlight on each ribbon layer.
    /// </summary>
    [Reactive] private double _edgeGlowStrength = DefaultEdgeGlowStrength;

    /// <summary>
    /// Speed multiplier for the ribbon animation.
    /// </summary>
    [Reactive] private double _animationSpeed = DefaultAnimationSpeed;

    /// <summary>
    /// Vertical travel range for the ribbon waves.
    /// </summary>
    [Reactive] private double _waveAmplitude = DefaultWaveAmplitude;

    /// <summary>
    /// Horizontal wave repetition across the top bar.
    /// </summary>
    [Reactive] private double _waveFrequency = DefaultWaveFrequency;

    /// <summary>
    /// Secondary wave detail used to break up the ribbon motion.
    /// </summary>
    [Reactive] private double _waveDetail = DefaultWaveDetail;

    /// <summary>
    /// Base thickness for each ribbon band.
    /// </summary>
    [Reactive] private double _ribbonThickness = DefaultRibbonThickness;

    /// <summary>
    /// Separation strength between ribbon layers.
    /// </summary>
    [Reactive] private double _layerSpacing = DefaultLayerSpacing;

    /// <summary>
    /// Strength of the shadowing around ribbon edges.
    /// </summary>
    [Reactive] private double _shadowStrength = DefaultShadowStrength;

    /// <summary>
    /// Width of the fade band measured outward from the cumulative ribbon edges.
    /// </summary>
    [Reactive] private double _edgeFadeWidth = DefaultEdgeFadeWidth;

    /// <summary>
    /// Strength of the cumulative ribbon edge fade.
    /// </summary>
    [Reactive] private double _edgeFadeStrength = DefaultEdgeFadeStrength;

    /// <summary>
    /// Per-layer parallax offset strength.
    /// </summary>
    [Reactive] private double _parallaxStrength = DefaultParallaxStrength;

    /// <summary>
    /// Per-layer parallax drift speed.
    /// </summary>
    [Reactive] private double _parallaxSpeed = DefaultParallaxSpeed;

    /// <summary>
    /// Sweeping sheen strength.
    /// </summary>
    [Reactive] private double _sheenStrength = DefaultSheenStrength;

    /// <summary>
    /// Sweeping sheen band width.
    /// </summary>
    [Reactive] private double _sheenWidth = DefaultSheenWidth;

    /// <summary>
    /// Sweeping sheen speed.
    /// </summary>
    [Reactive] private double _sheenSpeed = DefaultSheenSpeed;

    /// <summary>
    /// Horizontal sheen repetition.
    /// </summary>
    [Reactive] private double _sheenFrequency = DefaultSheenFrequency;

    /// <summary>
    /// Creates a copy of the settings.
    /// </summary>
    public TopBarAnimationSettings Clone()
    {
        return new TopBarAnimationSettings
        {
            RibbonCount = RibbonCount,
            EdgeGlowStrength = EdgeGlowStrength,
            AnimationSpeed = AnimationSpeed,
            WaveAmplitude = WaveAmplitude,
            WaveFrequency = WaveFrequency,
            WaveDetail = WaveDetail,
            RibbonThickness = RibbonThickness,
            LayerSpacing = LayerSpacing,
            ShadowStrength = ShadowStrength,
            EdgeFadeWidth = EdgeFadeWidth,
            EdgeFadeStrength = EdgeFadeStrength,
            ParallaxStrength = ParallaxStrength,
            ParallaxSpeed = ParallaxSpeed,
            SheenStrength = SheenStrength,
            SheenWidth = SheenWidth,
            SheenSpeed = SheenSpeed,
            SheenFrequency = SheenFrequency
        };
    }
}
