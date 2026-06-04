using B4U.ViewModels;
using ReactiveUI.SourceGenerators;

namespace B4U.Configuration;

/// <summary>
/// Available animated top-bar background patterns.
/// </summary>
public enum TopBarAnimationPattern
{
    /// <summary>
    /// Layered animated ribbon waves.
    /// </summary>
    Ribbon = 0,

    /// <summary>
    /// Horizontal volumetric ethereal streaks.
    /// </summary>
    Ethereal = 1,

    /// <summary>
    /// No animated top-bar background.
    /// </summary>
    None = 2
}

/// <summary>
/// Global settings for animated top-bar backgrounds.
/// </summary>
public partial class TopBarAnimationSettings : ViewModelBase
{
    /// <summary>
    /// Default animated top-bar background pattern.
    /// </summary>
    public const TopBarAnimationPattern DefaultPattern = TopBarAnimationPattern.Ribbon;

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
    public const double DefaultSheenStrength = 1.0;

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
    public const double DefaultSheenWidth = 0.17;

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
    /// Default speed multiplier for the ethereal animation.
    /// </summary>
    public const double DefaultEtherealSpeed = 0.4;

    /// <summary>
    /// Minimum speed multiplier for the ethereal animation.
    /// </summary>
    public const double MinEtherealSpeed = 0.0;

    /// <summary>
    /// Maximum speed multiplier for the ethereal animation.
    /// </summary>
    public const double MaxEtherealSpeed = 1.2;

    /// <summary>
    /// Default horizontal drift rate for ethereal streaks.
    /// </summary>
    public const double DefaultEtherealFlowSpeed = 0.2;

    /// <summary>
    /// Minimum horizontal drift rate for ethereal streaks.
    /// </summary>
    public const double MinEtherealFlowSpeed = 0.0;

    /// <summary>
    /// Maximum horizontal drift rate for ethereal streaks.
    /// </summary>
    public const double MaxEtherealFlowSpeed = 1.0;

    /// <summary>
    /// Default ethereal output brightness multiplier.
    /// </summary>
    public const double DefaultEtherealBrightness = 1.0;

    /// <summary>
    /// Minimum ethereal output brightness multiplier.
    /// </summary>
    public const double MinEtherealBrightness = 0.0;

    /// <summary>
    /// Maximum ethereal output brightness multiplier.
    /// </summary>
    public const double MaxEtherealBrightness = 3.0;

    /// <summary>
    /// Default outer marching step count for ethereal rendering.
    /// </summary>
    public const double DefaultEtherealIterations = 62.0;

    /// <summary>
    /// Minimum outer marching step count for ethereal rendering.
    /// </summary>
    public const double MinEtherealIterations = 8.0;

    /// <summary>
    /// Maximum outer marching step count for ethereal rendering.
    /// </summary>
    public const double MaxEtherealIterations = 80.0;

    /// <summary>
    /// Default ethereal base march step size.
    /// </summary>
    public const double DefaultEtherealStepBase = 0.025;

    /// <summary>
    /// Minimum ethereal base march step size.
    /// </summary>
    public const double MinEtherealStepBase = 0.005;

    /// <summary>
    /// Maximum ethereal base march step size.
    /// </summary>
    public const double MaxEtherealStepBase = 0.08;

    /// <summary>
    /// Default ethereal density-driven step growth.
    /// </summary>
    public const double DefaultEtherealStepGrowth = 0.12;

    /// <summary>
    /// Minimum ethereal density-driven step growth.
    /// </summary>
    public const double MinEtherealStepGrowth = 0.02;

    /// <summary>
    /// Maximum ethereal density-driven step growth.
    /// </summary>
    public const double MaxEtherealStepGrowth = 0.35;

    /// <summary>
    /// Default inner detail contribution for ethereal rendering.
    /// </summary>
    public const double DefaultEtherealDetailStrength = 0.45;

    /// <summary>
    /// Minimum inner detail contribution for ethereal rendering.
    /// </summary>
    public const double MinEtherealDetailStrength = 0.0;

    /// <summary>
    /// Maximum inner detail contribution for ethereal rendering.
    /// </summary>
    public const double MaxEtherealDetailStrength = 2.0;

    /// <summary>
    /// Default vertical squash for ethereal structures.
    /// </summary>
    public const double DefaultEtherealVerticalSquash = 1.0;

    /// <summary>
    /// Minimum vertical squash for ethereal structures.
    /// </summary>
    public const double MinEtherealVerticalSquash = 0.4;

    /// <summary>
    /// Maximum vertical squash for ethereal structures.
    /// </summary>
    public const double MaxEtherealVerticalSquash = 2.4;

    /// <summary>
    /// Default center-to-edge falloff strength for ethereal rendering.
    /// </summary>
    public const double DefaultEtherealFalloff = 1.0;

    /// <summary>
    /// Minimum center-to-edge falloff strength for ethereal rendering.
    /// </summary>
    public const double MinEtherealFalloff = 0.2;

    /// <summary>
    /// Maximum center-to-edge falloff strength for ethereal rendering.
    /// </summary>
    public const double MaxEtherealFalloff = 3.0;

    /// <summary>
    /// Default visible band height for ethereal rendering.
    /// </summary>
    public const double DefaultEtherealBandHeight = 0.55;

    /// <summary>
    /// Minimum visible band height for ethereal rendering.
    /// </summary>
    public const double MinEtherealBandHeight = 0.1;

    /// <summary>
    /// Maximum visible band height for ethereal rendering.
    /// </summary>
    public const double MaxEtherealBandHeight = 1.0;

    /// <summary>
    /// Default visible band softness for ethereal rendering.
    /// </summary>
    public const double DefaultEtherealBandSoftness = 0.5;

    /// <summary>
    /// Minimum visible band softness for ethereal rendering.
    /// </summary>
    public const double MinEtherealBandSoftness = 0.0;

    /// <summary>
    /// Maximum visible band softness for ethereal rendering.
    /// </summary>
    public const double MaxEtherealBandSoftness = 0.5;

    /// <summary>
    /// Default horizontal center for ethereal light concentration (0 = left, 1 = right).
    /// </summary>
    public const double DefaultEtherealLightCenterX = 0.5;

    /// <summary>
    /// Minimum horizontal center for ethereal light concentration.
    /// </summary>
    public const double MinEtherealLightCenterX = 0.0;

    /// <summary>
    /// Maximum horizontal center for ethereal light concentration.
    /// </summary>
    public const double MaxEtherealLightCenterX = 1.0;

    /// <summary>
    /// Default red tint weighting for ethereal color.
    /// </summary>
    public const double DefaultEtherealTintRed = 1.5;

    /// <summary>
    /// Minimum red tint weighting for ethereal color.
    /// </summary>
    public const double MinEtherealTintRed = 0.0;

    /// <summary>
    /// Maximum red tint weighting for ethereal color.
    /// </summary>
    public const double MaxEtherealTintRed = 4.0;

    /// <summary>
    /// Default green tint weighting for ethereal color.
    /// </summary>
    public const double DefaultEtherealTintGreen = 0.5;

    /// <summary>
    /// Minimum green tint weighting for ethereal color.
    /// </summary>
    public const double MinEtherealTintGreen = 0.0;

    /// <summary>
    /// Maximum green tint weighting for ethereal color.
    /// </summary>
    public const double MaxEtherealTintGreen = 4.0;

    /// <summary>
    /// Default blue tint weighting for ethereal color.
    /// </summary>
    public const double DefaultEtherealTintBlue = 3.0;

    /// <summary>
    /// Minimum blue tint weighting for ethereal color.
    /// </summary>
    public const double MinEtherealTintBlue = 0.0;

    /// <summary>
    /// Maximum blue tint weighting for ethereal color.
    /// </summary>
    public const double MaxEtherealTintBlue = 4.0;

    /// <summary>
    /// Selected animated top-bar background pattern.
    /// </summary>
    [Reactive] private TopBarAnimationPattern _pattern = DefaultPattern;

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

    [Reactive] private double _etherealSpeed = DefaultEtherealSpeed;
    [Reactive] private double _etherealFlowSpeed = DefaultEtherealFlowSpeed;
    [Reactive] private double _etherealBrightness = DefaultEtherealBrightness;
    [Reactive] private double _etherealIterations = DefaultEtherealIterations;
    [Reactive] private double _etherealStepBase = DefaultEtherealStepBase;
    [Reactive] private double _etherealStepGrowth = DefaultEtherealStepGrowth;
    [Reactive] private double _etherealDetailStrength = DefaultEtherealDetailStrength;
    [Reactive] private double _etherealVerticalSquash = DefaultEtherealVerticalSquash;
    [Reactive] private double _etherealFalloff = DefaultEtherealFalloff;
    [Reactive] private double _etherealBandHeight = DefaultEtherealBandHeight;
    [Reactive] private double _etherealBandSoftness = DefaultEtherealBandSoftness;
    [Reactive] private double _etherealLightCenterX = DefaultEtherealLightCenterX;
    [Reactive] private double _etherealTintRed = DefaultEtherealTintRed;
    [Reactive] private double _etherealTintGreen = DefaultEtherealTintGreen;
    [Reactive] private double _etherealTintBlue = DefaultEtherealTintBlue;

    /// <summary>
    /// Creates a copy of the settings.
    /// </summary>
    public TopBarAnimationSettings Clone()
    {
        return new TopBarAnimationSettings
        {
            Pattern = Pattern,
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
            SheenFrequency = SheenFrequency,
            EtherealSpeed = EtherealSpeed,
            EtherealFlowSpeed = EtherealFlowSpeed,
            EtherealBrightness = EtherealBrightness,
            EtherealIterations = EtherealIterations,
            EtherealStepBase = EtherealStepBase,
            EtherealStepGrowth = EtherealStepGrowth,
            EtherealDetailStrength = EtherealDetailStrength,
            EtherealVerticalSquash = EtherealVerticalSquash,
            EtherealFalloff = EtherealFalloff,
            EtherealBandHeight = EtherealBandHeight,
            EtherealBandSoftness = EtherealBandSoftness,
            EtherealLightCenterX = EtherealLightCenterX,
            EtherealTintRed = EtherealTintRed,
            EtherealTintGreen = EtherealTintGreen,
            EtherealTintBlue = EtherealTintBlue
        };
    }
}
