using System;
using System.Collections.Generic;
using B4U.ViewModels;
using B4U.Shaders;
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
    None = 2,

    /// <summary>
    /// Animated flipping-glass orb field.
    /// </summary>
    FlippingGlass = 3,

    /// <summary>
    /// Legacy serialized value for the removed horizontal firewall flow field; normalized to Ribbon.
    /// </summary>
    FlowCanvas = 4,

    /// <summary>
    /// Pulsating plasma ring with a shared field of ethereal sheets.
    /// </summary>
    FlagellumVoid = 5,

    /// <summary>Animated kaleidoscopic spiral field.</summary>
    GroovySeizure = 6,

    /// <summary>Animated B4U perspective-column and logo field.</summary>
    Vanity = 7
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
    public const double DefaultEtherealSpeed = 0.2;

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
    public const double DefaultEtherealIterations = 36.0;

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
    public const double DefaultEtherealStepBase = 0.02;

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
    public const double DefaultEtherealStepGrowth = 0.25;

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
    public const double DefaultEtherealDetailStrength = 0.5;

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
    public const double DefaultEtherealFalloff = 0.9;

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
    public const double DefaultEtherealBandHeight = 1.0;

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
    public const double DefaultEtherealBandSoftness = 0.2;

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
    public const double DefaultEtherealTintRed = 2.2;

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
    public const double DefaultEtherealTintGreen = 0.6;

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
    public const double DefaultEtherealTintBlue = 3.6;

    /// <summary>
    /// Minimum blue tint weighting for ethereal color.
    /// </summary>
    public const double MinEtherealTintBlue = 0.0;

    /// <summary>
    /// Maximum blue tint weighting for ethereal color.
    /// </summary>
    public const double MaxEtherealTintBlue = 4.0;

    /// <summary>
    /// Default number of orbiting flipping-glass orbs.
    /// </summary>
    public const int DefaultFlippingGlassOrbCount = 20;

    /// <summary>
    /// Minimum number of orbiting flipping-glass orbs.
    /// </summary>
    public const int MinFlippingGlassOrbCount = 1;

    /// <summary>
    /// Maximum number of orbiting flipping-glass orbs.
    /// </summary>
    public const int MaxFlippingGlassOrbCount = 64;

    /// <summary>
    /// Default flipping-glass field zoom.
    /// </summary>
    public const double DefaultFlippingGlassZoom = 1079.27;

    /// <summary>
    /// Minimum flipping-glass field zoom.
    /// </summary>
    public const double MinFlippingGlassZoom = 1.0;

    /// <summary>
    /// Maximum flipping-glass field zoom.
    /// </summary>
    public const double MaxFlippingGlassZoom = 3000.0;

    /// <summary>
    /// Default flipping-glass animation speed.
    /// </summary>
    public const double DefaultFlippingGlassAnimationSpeed = 0.50;

    /// <summary>
    /// Minimum flipping-glass animation speed.
    /// </summary>
    public const double MinFlippingGlassAnimationSpeed = 0.0;

    /// <summary>
    /// Maximum flipping-glass animation speed.
    /// </summary>
    public const double MaxFlippingGlassAnimationSpeed = 2.0;

    /// <summary>
    /// Default vertical shear applied between flipping-glass orbs.
    /// </summary>
    public const double DefaultFlippingGlassShearStrength = 0.001;

    /// <summary>
    /// Minimum flipping-glass vertical shear.
    /// </summary>
    public const double MinFlippingGlassShearStrength = 0.0;

    /// <summary>
    /// Maximum flipping-glass vertical shear.
    /// </summary>
    public const double MaxFlippingGlassShearStrength = 0.02;

    /// <summary>
    /// Default per-orb warp divisor.
    /// </summary>
    public const double DefaultFlippingGlassWarpIndexDivisor = 0.2;

    /// <summary>
    /// Minimum per-orb warp divisor.
    /// </summary>
    public const double MinFlippingGlassWarpIndexDivisor = 0.001;

    /// <summary>
    /// Maximum per-orb warp divisor.
    /// </summary>
    public const double MaxFlippingGlassWarpIndexDivisor = 1.0;

    /// <summary>
    /// Default flipping-glass warp strength.
    /// </summary>
    public const double DefaultFlippingGlassWarpStrength = 0.21;

    /// <summary>
    /// Minimum flipping-glass warp strength.
    /// </summary>
    public const double MinFlippingGlassWarpStrength = 0.0;

    /// <summary>
    /// Maximum flipping-glass warp strength.
    /// </summary>
    public const double MaxFlippingGlassWarpStrength = 1.0;

    /// <summary>
    /// Default horizontal warp frequency.
    /// </summary>
    public const double DefaultFlippingGlassWarpXFrequency = 9.32;

    /// <summary>
    /// Minimum horizontal warp frequency.
    /// </summary>
    public const double MinFlippingGlassWarpXFrequency = 0.1;

    /// <summary>
    /// Maximum horizontal warp frequency.
    /// </summary>
    public const double MaxFlippingGlassWarpXFrequency = 50.0;

    /// <summary>
    /// Default vertical warp frequency.
    /// </summary>
    public const double DefaultFlippingGlassWarpYFrequency = 16.92;

    /// <summary>
    /// Minimum vertical warp frequency.
    /// </summary>
    public const double MinFlippingGlassWarpYFrequency = 0.1;

    /// <summary>
    /// Maximum vertical warp frequency.
    /// </summary>
    public const double MaxFlippingGlassWarpYFrequency = 50.0;

    /// <summary>
    /// Default time divisor for vertical warp motion.
    /// </summary>
    public const double DefaultFlippingGlassWarpTimeDivisor = 30.0;

    /// <summary>
    /// Minimum time divisor for vertical warp motion.
    /// </summary>
    public const double MinFlippingGlassWarpTimeDivisor = 0.1;

    /// <summary>
    /// Maximum time divisor for vertical warp motion.
    /// </summary>
    public const double MaxFlippingGlassWarpTimeDivisor = 200.0;

    /// <summary>
    /// Default scale of the orb distance field along its path.
    /// </summary>
    public const double DefaultFlippingGlassOrbScale = 8.0;

    /// <summary>
    /// Minimum scale of the orb distance field along its path.
    /// </summary>
    public const double MinFlippingGlassOrbScale = 0.1;

    /// <summary>
    /// Maximum scale of the orb distance field along its path.
    /// </summary>
    public const double MaxFlippingGlassOrbScale = 100.0;

    /// <summary>
    /// Default depth multiplier for orb contours.
    /// </summary>
    public const double DefaultFlippingGlassOrbDepth = 10.9;

    /// <summary>
    /// Minimum depth multiplier for orb contours.
    /// </summary>
    public const double MinFlippingGlassOrbDepth = 0.0;

    /// <summary>
    /// Maximum depth multiplier for orb contours.
    /// </summary>
    public const double MaxFlippingGlassOrbDepth = 20.0;

    /// <summary>
    /// Default orbit path phase multiplier.
    /// </summary>
    public const double DefaultFlippingGlassPathMultiplier = 3.0;

    /// <summary>
    /// Minimum orbit path phase multiplier.
    /// </summary>
    public const double MinFlippingGlassPathMultiplier = 0.1;

    /// <summary>
    /// Maximum orbit path phase multiplier.
    /// </summary>
    public const double MaxFlippingGlassPathMultiplier = 20.0;

    /// <summary>
    /// Default orbit path frequency.
    /// </summary>
    public const double DefaultFlippingGlassPathFrequency = 23.1;

    /// <summary>
    /// Minimum orbit path frequency.
    /// </summary>
    public const double MinFlippingGlassPathFrequency = 0.1;

    /// <summary>
    /// Maximum orbit path frequency.
    /// </summary>
    public const double MaxFlippingGlassPathFrequency = 100.0;

    /// <summary>
    /// Default vertical orbit path frequency.
    /// </summary>
    public const double DefaultFlippingGlassPathYFrequency = 3.5795;

    /// <summary>
    /// Minimum vertical orbit path frequency.
    /// </summary>
    public const double MinFlippingGlassPathYFrequency = 0.1;

    /// <summary>
    /// Maximum vertical orbit path frequency.
    /// </summary>
    public const double MaxFlippingGlassPathYFrequency = 20.0;

    /// <summary>
    /// Default field wave frequency.
    /// </summary>
    public const double DefaultFlippingGlassFieldFrequency = 203.28;

    /// <summary>
    /// Minimum field wave frequency.
    /// </summary>
    public const double MinFlippingGlassFieldFrequency = 0.1;

    /// <summary>
    /// Maximum field wave frequency.
    /// </summary>
    public const double MaxFlippingGlassFieldFrequency = 1000.0;

    /// <summary>
    /// Default path time divisor.
    /// </summary>
    public const double DefaultFlippingGlassPathTimeDivisor = 100.0;

    /// <summary>
    /// Minimum path time divisor.
    /// </summary>
    public const double MinFlippingGlassPathTimeDivisor = 0.1;

    /// <summary>
    /// Maximum path time divisor.
    /// </summary>
    public const double MaxFlippingGlassPathTimeDivisor = 300.0;

    /// <summary>
    /// Default palette phase.
    /// </summary>
    public const double DefaultFlippingGlassColorPhase = 5.0;

    /// <summary>
    /// Minimum palette phase.
    /// </summary>
    public const double MinFlippingGlassColorPhase = -20.0;

    /// <summary>
    /// Maximum palette phase.
    /// </summary>
    public const double MaxFlippingGlassColorPhase = 20.0;

    /// <summary>
    /// Default palette cycle divisor.
    /// </summary>
    public const double DefaultFlippingGlassColorCycle = 5.0;

    /// <summary>
    /// Minimum palette cycle divisor.
    /// </summary>
    public const double MinFlippingGlassColorCycle = 0.1;

    /// <summary>
    /// Maximum palette cycle divisor.
    /// </summary>
    public const double MaxFlippingGlassColorCycle = 50.0;

    /// <summary>
    /// Default RGB phase spread.
    /// </summary>
    public const double DefaultFlippingGlassColorSpread = 0.6666667;

    /// <summary>
    /// Minimum RGB phase spread.
    /// </summary>
    public const double MinFlippingGlassColorSpread = 0.0;

    /// <summary>
    /// Maximum RGB phase spread.
    /// </summary>
    public const double MaxFlippingGlassColorSpread = 2.0;

    /// <summary>
    /// Default red phase axis value.
    /// </summary>
    public const double DefaultFlippingGlassColorAxisRed = 0.0;

    /// <summary>
    /// Default green phase axis value.
    /// </summary>
    public const double DefaultFlippingGlassColorAxisGreen = 10.0;

    /// <summary>
    /// Default blue phase axis value.
    /// </summary>
    public const double DefaultFlippingGlassColorAxisBlue = -1.0;

    /// <summary>
    /// Minimum RGB phase axis value.
    /// </summary>
    public const double MinFlippingGlassColorAxis = -10.0;

    /// <summary>
    /// Maximum RGB phase axis value.
    /// </summary>
    public const double MaxFlippingGlassColorAxis = 10.0;

    /// <summary>
    /// Default flipping-glass brightness multiplier.
    /// </summary>
    public const double DefaultFlippingGlassBrightness = 1.0;

    /// <summary>
    /// Minimum flipping-glass brightness multiplier.
    /// </summary>
    public const double MinFlippingGlassBrightness = 0.0;

    /// <summary>
    /// Maximum flipping-glass brightness multiplier.
    /// </summary>
    public const double MaxFlippingGlassBrightness = 5.0;

    /// <summary>
    /// Default flipping-glass output gamma.
    /// </summary>
    public const double DefaultFlippingGlassGamma = 3.57;

    /// <summary>
    /// Minimum flipping-glass output gamma.
    /// </summary>
    public const double MinFlippingGlassGamma = 0.1;

    /// <summary>
    /// Maximum flipping-glass output gamma.
    /// </summary>
    public const double MaxFlippingGlassGamma = 8.0;

    /// <summary>
    /// Default flipping-glass rotation in degrees.
    /// </summary>
    public const double DefaultFlippingGlassRotation = 90.0;

    /// <summary>
    /// Minimum flipping-glass rotation in degrees.
    /// </summary>
    public const double MinFlippingGlassRotation = 0.0;

    /// <summary>
    /// Maximum flipping-glass rotation in degrees.
    /// </summary>
    public const double MaxFlippingGlassRotation = 360.0;

    public const double DefaultFlowCanvasSpeed = 1.0;
    public const double MinFlowCanvasSpeed = 0.0;
    public const double MaxFlowCanvasSpeed = 3.0;
    public const int DefaultFlowCanvasRaySteps = 20;
    public const int MinFlowCanvasRaySteps = 6;
    public const int MaxFlowCanvasRaySteps = 32;
    public const int DefaultFlowCanvasTurbulenceSteps = 7;
    public const int MinFlowCanvasTurbulenceSteps = 1;
    public const int MaxFlowCanvasTurbulenceSteps = 10;
    public const double DefaultFlowCanvasTurbulenceStrength = 1.0;
    public const double MinFlowCanvasTurbulenceStrength = 0.0;
    public const double MaxFlowCanvasTurbulenceStrength = 2.0;
    public const double DefaultFlowCanvasBrightness = 1.0;
    public const double MinFlowCanvasBrightness = 0.0;
    public const double MaxFlowCanvasBrightness = 3.0;
    public const double DefaultFlowCanvasBandHeight = 0.78;
    public const double MinFlowCanvasBandHeight = 0.1;
    public const double MaxFlowCanvasBandHeight = 1.0;
    public const double DefaultFlowCanvasBandSoftness = 0.14;
    public const double MinFlowCanvasBandSoftness = 0.0;
    public const double MaxFlowCanvasBandSoftness = 0.5;
    public const double DefaultFlowCanvasHorizontalDetail = 4.0;
    public const double MinFlowCanvasHorizontalDetail = 1.0;
    public const double MaxFlowCanvasHorizontalDetail = 12.0;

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

    [Reactive] private int _flippingGlassOrbCount = DefaultFlippingGlassOrbCount;
    [Reactive] private double _flippingGlassZoom = DefaultFlippingGlassZoom;
    [Reactive] private double _flippingGlassAnimationSpeed = DefaultFlippingGlassAnimationSpeed;
    [Reactive] private double _flippingGlassShearStrength = DefaultFlippingGlassShearStrength;
    [Reactive] private double _flippingGlassWarpIndexDivisor = DefaultFlippingGlassWarpIndexDivisor;
    [Reactive] private double _flippingGlassWarpStrength = DefaultFlippingGlassWarpStrength;
    [Reactive] private double _flippingGlassWarpXFrequency = DefaultFlippingGlassWarpXFrequency;
    [Reactive] private double _flippingGlassWarpYFrequency = DefaultFlippingGlassWarpYFrequency;
    [Reactive] private double _flippingGlassWarpTimeDivisor = DefaultFlippingGlassWarpTimeDivisor;
    [Reactive] private double _flippingGlassOrbScale = DefaultFlippingGlassOrbScale;
    [Reactive] private double _flippingGlassOrbDepth = DefaultFlippingGlassOrbDepth;
    [Reactive] private double _flippingGlassPathMultiplier = DefaultFlippingGlassPathMultiplier;
    [Reactive] private double _flippingGlassPathFrequency = DefaultFlippingGlassPathFrequency;
    [Reactive] private double _flippingGlassPathYFrequency = DefaultFlippingGlassPathYFrequency;
    [Reactive] private double _flippingGlassFieldFrequency = DefaultFlippingGlassFieldFrequency;
    [Reactive] private double _flippingGlassPathTimeDivisor = DefaultFlippingGlassPathTimeDivisor;
    [Reactive] private double _flippingGlassColorPhase = DefaultFlippingGlassColorPhase;
    [Reactive] private double _flippingGlassColorCycle = DefaultFlippingGlassColorCycle;
    [Reactive] private double _flippingGlassColorSpread = DefaultFlippingGlassColorSpread;
    [Reactive] private double _flippingGlassColorAxisRed = DefaultFlippingGlassColorAxisRed;
    [Reactive] private double _flippingGlassColorAxisGreen = DefaultFlippingGlassColorAxisGreen;
    [Reactive] private double _flippingGlassColorAxisBlue = DefaultFlippingGlassColorAxisBlue;
    [Reactive] private double _flippingGlassBrightness = DefaultFlippingGlassBrightness;
    [Reactive] private double _flippingGlassGamma = DefaultFlippingGlassGamma;
    [Reactive] private double _flippingGlassRotation = DefaultFlippingGlassRotation;

    [Reactive] private double _flowCanvasSpeed = DefaultFlowCanvasSpeed;
    [Reactive] private int _flowCanvasRaySteps = DefaultFlowCanvasRaySteps;
    [Reactive] private int _flowCanvasTurbulenceSteps = DefaultFlowCanvasTurbulenceSteps;
    [Reactive] private double _flowCanvasTurbulenceStrength = DefaultFlowCanvasTurbulenceStrength;
    [Reactive] private double _flowCanvasBrightness = DefaultFlowCanvasBrightness;
    [Reactive] private double _flowCanvasBandHeight = DefaultFlowCanvasBandHeight;
    [Reactive] private double _flowCanvasBandSoftness = DefaultFlowCanvasBandSoftness;
    [Reactive] private double _flowCanvasHorizontalDetail = DefaultFlowCanvasHorizontalDetail;

    /// <summary>
    /// Generated-shader values keyed by stable shader ID and uniform component name.
    /// </summary>
    [Reactive] private System.Collections.Generic.Dictionary<string, double> _shaderUniformValues = new(StringComparer.Ordinal);

    /// <summary>Gets a persisted uniform value or its generated source default.</summary>
    public double GetShaderUniformValue(string shaderId, ShaderUniformDefinition uniform)
    {
        string key = CreateShaderUniformKey(shaderId, uniform.DisplayName);
        double value = ShaderUniformValues.TryGetValue(key, out double stored) ? stored : uniform.DefaultValue;
        return Math.Clamp(value, uniform.Minimum, uniform.Maximum);
    }

    /// <summary>Updates one generated-shader uniform using copy-on-write reactive state.</summary>
    public void SetShaderUniformValue(string shaderId, ShaderUniformDefinition uniform, double value)
    {
        Dictionary<string, double> updated = new(ShaderUniformValues, StringComparer.Ordinal)
        {
            [CreateShaderUniformKey(shaderId, uniform.DisplayName)] = Math.Clamp(value, uniform.Minimum, uniform.Maximum)
        };
        ShaderUniformValues = updated;
    }

    /// <summary>Updates a complete generated-shader parameter set with one reactive notification.</summary>
    public void SetShaderUniformValues(
        string shaderId,
        IReadOnlyList<ShaderUniformDefinition> uniforms,
        IReadOnlyList<double> values)
    {
        if (uniforms.Count != values.Count)
            throw new ArgumentException("Uniform definitions and values must have matching counts.", nameof(values));

        Dictionary<string, double> updated = new(ShaderUniformValues, StringComparer.Ordinal);
        bool changed = false;
        for (int index = 0; index < uniforms.Count; index++)
        {
            ShaderUniformDefinition uniform = uniforms[index];
            string key = CreateShaderUniformKey(shaderId, uniform.DisplayName);
            double next = Math.Clamp(values[index], uniform.Minimum, uniform.Maximum);
            double current = updated.TryGetValue(key, out double stored) ? stored : uniform.DefaultValue;
            if (Math.Abs(current - next) <= 0.000001d) continue;
            updated[key] = next;
            changed = true;
        }
        if (changed) ShaderUniformValues = updated;
    }

    private static string CreateShaderUniformKey(string shaderId, string uniformName) => shaderId + "/" + uniformName;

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
            EtherealTintBlue = EtherealTintBlue,
            FlippingGlassOrbCount = FlippingGlassOrbCount,
            FlippingGlassZoom = FlippingGlassZoom,
            FlippingGlassAnimationSpeed = FlippingGlassAnimationSpeed,
            FlippingGlassShearStrength = FlippingGlassShearStrength,
            FlippingGlassWarpIndexDivisor = FlippingGlassWarpIndexDivisor,
            FlippingGlassWarpStrength = FlippingGlassWarpStrength,
            FlippingGlassWarpXFrequency = FlippingGlassWarpXFrequency,
            FlippingGlassWarpYFrequency = FlippingGlassWarpYFrequency,
            FlippingGlassWarpTimeDivisor = FlippingGlassWarpTimeDivisor,
            FlippingGlassOrbScale = FlippingGlassOrbScale,
            FlippingGlassOrbDepth = FlippingGlassOrbDepth,
            FlippingGlassPathMultiplier = FlippingGlassPathMultiplier,
            FlippingGlassPathFrequency = FlippingGlassPathFrequency,
            FlippingGlassPathYFrequency = FlippingGlassPathYFrequency,
            FlippingGlassFieldFrequency = FlippingGlassFieldFrequency,
            FlippingGlassPathTimeDivisor = FlippingGlassPathTimeDivisor,
            FlippingGlassColorPhase = FlippingGlassColorPhase,
            FlippingGlassColorCycle = FlippingGlassColorCycle,
            FlippingGlassColorSpread = FlippingGlassColorSpread,
            FlippingGlassColorAxisRed = FlippingGlassColorAxisRed,
            FlippingGlassColorAxisGreen = FlippingGlassColorAxisGreen,
            FlippingGlassColorAxisBlue = FlippingGlassColorAxisBlue,
            FlippingGlassBrightness = FlippingGlassBrightness,
            FlippingGlassGamma = FlippingGlassGamma,
            FlippingGlassRotation = FlippingGlassRotation,
            FlowCanvasSpeed = FlowCanvasSpeed,
            FlowCanvasRaySteps = FlowCanvasRaySteps,
            FlowCanvasTurbulenceSteps = FlowCanvasTurbulenceSteps,
            FlowCanvasTurbulenceStrength = FlowCanvasTurbulenceStrength,
            FlowCanvasBrightness = FlowCanvasBrightness,
            FlowCanvasBandHeight = FlowCanvasBandHeight,
            FlowCanvasBandSoftness = FlowCanvasBandSoftness,
            FlowCanvasHorizontalDetail = FlowCanvasHorizontalDetail,
            ShaderUniformValues = new Dictionary<string, double>(ShaderUniformValues, StringComparer.Ordinal)
        };
    }
}
