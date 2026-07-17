using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Disposables;
using B4U.Configuration;
using B4U.Generated.Shaders;
using B4U.Shaders;
using B4U.Shaders.Runtime;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Represents a selectable top-bar animation pattern.
/// </summary>
public class AnimationPatternOption
{
    public string Name { get; }
    public TopBarAnimationPattern Pattern { get; }
    public string Description { get; }

    public AnimationPatternOption(string name, TopBarAnimationPattern pattern, string description)
    {
        Name = name;
        Pattern = pattern;
        Description = description;
    }
}

/// <summary>Editable production setting generated from one shader uniform component.</summary>
public partial class ShaderParameterViewModel : ViewModelBase
{
    /// <summary>Initializes a generated shader parameter.</summary>
    public ShaderParameterViewModel(string shaderId, ShaderUniformDefinition definition, double value)
    {
        ShaderId = shaderId;
        Definition = definition;
        _value = value;
    }

    /// <summary>Stable owning shader ID.</summary>
    public string ShaderId { get; }

    /// <summary>Generated uniform metadata.</summary>
    public ShaderUniformDefinition Definition { get; }

    /// <summary>Readable label derived from the uniform name.</summary>
    public string Name => string.Join(" ", Definition.DisplayName
        .Replace("u_", string.Empty, StringComparison.Ordinal)
        .Replace('_', ' ')
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    /// <summary>Authored help text.</summary>
    public string Description => Definition.Description;

    /// <summary>Minimum slider value.</summary>
    public double Minimum => Definition.Minimum;

    /// <summary>Maximum slider value.</summary>
    public double Maximum => Definition.Maximum;

    /// <summary>Slider increment inferred from authored intent and range.</summary>
    public double TickFrequency => Definition.IsIntegral ? 1d : Math.Max((Maximum - Minimum) / 100d, 0.0001d);

    /// <summary>Whether the value snaps to integral ticks.</summary>
    public bool IsSnapToTickEnabled => Definition.IsIntegral;

    /// <summary>Current staged value.</summary>
    [Reactive] private double _value;

    /// <summary>Restores this parameter to the default authored in the shader source.</summary>
    [ReactiveCommand]
    private void Reset()
    {
        Value = Definition.DefaultValue;
    }
}

/// <summary>A source-ordered product group of generated shader parameters.</summary>
public sealed record ShaderParameterGroupViewModel(string Name, IReadOnlyList<ShaderParameterViewModel> Parameters);

public partial class SettingsDialogViewModel
{
    private bool _isApplyingAnimationSnapshot;

    private TopBarAnimationPattern _originalAnimationPattern;
    private int _originalRibbonCount;
    private double _originalEdgeGlowStrength;
    private double _originalAnimationSpeed;
    private double _originalWaveAmplitude;
    private double _originalWaveFrequency;
    private double _originalWaveDetail;
    private double _originalRibbonThickness;
    private double _originalLayerSpacing;
    private double _originalShadowStrength;
    private double _originalEdgeFadeWidth;
    private double _originalEdgeFadeStrength;
    private double _originalParallaxStrength;
    private double _originalParallaxSpeed;
    private double _originalSheenStrength;
    private double _originalSheenWidth;
    private double _originalSheenSpeed;
    private double _originalSheenFrequency;
    private double _originalEtherealSpeed;
    private double _originalEtherealFlowSpeed;
    private double _originalEtherealBrightness;
    private double _originalEtherealIterations;
    private double _originalEtherealStepBase;
    private double _originalEtherealStepGrowth;
    private double _originalEtherealDetailStrength;
    private double _originalEtherealVerticalSquash;
    private double _originalEtherealFalloff;
    private double _originalEtherealBandHeight;
    private double _originalEtherealBandSoftness;
    private double _originalEtherealLightCenterX;
    private double _originalEtherealTintRed;
    private double _originalEtherealTintGreen;
    private double _originalEtherealTintBlue;
    private int _originalFlippingGlassOrbCount;
    private double _originalFlippingGlassZoom;
    private double _originalFlippingGlassAnimationSpeed;
    private double _originalFlippingGlassShearStrength;
    private double _originalFlippingGlassWarpIndexDivisor;
    private double _originalFlippingGlassWarpStrength;
    private double _originalFlippingGlassWarpXFrequency;
    private double _originalFlippingGlassWarpYFrequency;
    private double _originalFlippingGlassWarpTimeDivisor;
    private double _originalFlippingGlassOrbScale;
    private double _originalFlippingGlassOrbDepth;
    private double _originalFlippingGlassPathMultiplier;
    private double _originalFlippingGlassPathFrequency;
    private double _originalFlippingGlassPathYFrequency;
    private double _originalFlippingGlassFieldFrequency;
    private double _originalFlippingGlassPathTimeDivisor;
    private double _originalFlippingGlassColorPhase;
    private double _originalFlippingGlassColorCycle;
    private double _originalFlippingGlassColorSpread;
    private double _originalFlippingGlassColorAxisRed;
    private double _originalFlippingGlassColorAxisGreen;
    private double _originalFlippingGlassColorAxisBlue;
    private double _originalFlippingGlassBrightness;
    private double _originalFlippingGlassGamma;
    private double _originalFlippingGlassRotation;
    private double _originalFlowCanvasSpeed;
    private int _originalFlowCanvasRaySteps;
    private int _originalFlowCanvasTurbulenceSteps;
    private double _originalFlowCanvasTurbulenceStrength;
    private double _originalFlowCanvasBrightness;
    private double _originalFlowCanvasBandHeight;
    private double _originalFlowCanvasBandSoftness;
    private double _originalFlowCanvasHorizontalDetail;
    private Dictionary<string, double> _originalShaderUniformValues = new(StringComparer.Ordinal);
    private CompositeDisposable _generatedShaderSubscriptions = new();

    /// <summary>
    /// Available top-bar animation pattern options.
    /// </summary>
    public ObservableCollection<AnimationPatternOption> AnimationPatternOptions { get; } =
    [
        new AnimationPatternOption("None", TopBarAnimationPattern.None, "No animated top bar background"),
        new AnimationPatternOption("Ribbon", TopBarAnimationPattern.Ribbon, "Layered wave ribbons"),
        new AnimationPatternOption("Ethereal", TopBarAnimationPattern.Ethereal, "Volumetric horizontal light streaks"),
        new AnimationPatternOption("Flipping Glass", TopBarAnimationPattern.FlippingGlass, "Orbiting contoured glass field"),
        new AnimationPatternOption("Flagellum Void", TopBarAnimationPattern.FlagellumVoid, "Pulsating plasma ring and ethereal sheets"),
        new AnimationPatternOption("Groovy Seizure", TopBarAnimationPattern.GroovySeizure, "Kaleidoscopic animated spiral field"),
        new AnimationPatternOption("Vanity", TopBarAnimationPattern.Vanity, "B4U perspective columns and animated logo"),
    ];

    /// <summary>
    /// Currently selected top-bar animation pattern.
    /// </summary>
    [Reactive] private AnimationPatternOption? _selectedAnimationPattern;

    /// <summary>
    /// True when the ribbon animation pattern is selected.
    /// </summary>
    public bool IsRibbonPatternSelected => SelectedAnimationPattern?.Pattern == TopBarAnimationPattern.Ribbon;

    /// <summary>True when the retained legacy Ribbon editor should be shown.</summary>
    public bool IsLegacyRibbonPatternSelected => IsRibbonPatternSelected && GetSelectedShaderDefinition() is null;

    /// <summary>
    /// True when the ethereal animation pattern is selected.
    /// </summary>
    public bool IsEtherealPatternSelected => SelectedAnimationPattern?.Pattern == TopBarAnimationPattern.Ethereal;

    /// <summary>True when the retained legacy Ethereal editor should be shown.</summary>
    public bool IsLegacyEtherealPatternSelected => IsEtherealPatternSelected && GetSelectedShaderDefinition() is null;

    /// <summary>
    /// True when the flipping-glass animation pattern is selected.
    /// </summary>
    public bool IsFlippingGlassPatternSelected => SelectedAnimationPattern?.Pattern == TopBarAnimationPattern.FlippingGlass;

    /// <summary>True when the retained legacy Flipping Glass editor should be shown.</summary>
    public bool IsLegacyFlippingGlassPatternSelected => IsFlippingGlassPatternSelected && GetSelectedShaderDefinition() is null;

    /// <summary>True when the generated Flagellum Void shader is selected.</summary>
    public bool IsFlagellumVoidPatternSelected => SelectedAnimationPattern?.Pattern == TopBarAnimationPattern.FlagellumVoid;

    /// <summary>True when the selected pattern is backed by the generated shader pipeline.</summary>
    public bool IsGeneratedShaderPatternSelected => GetSelectedShaderDefinition() is not null;

    /// <summary>
    /// True when no animation pattern is selected.
    /// </summary>
    public bool IsNoAnimationPatternSelected => SelectedAnimationPattern?.Pattern == TopBarAnimationPattern.None;

    /// <summary>
    /// Number of ribbons rendered in the top-bar ribbon animation.
    /// </summary>
    [Reactive] private int _ribbonCount = TopBarAnimationSettings.DefaultRibbonCount;
    public int MinRibbonCount => TopBarAnimationSettings.MinRibbonCount;
    public int MaxRibbonCount => TopBarAnimationSettings.MaxRibbonCount;

    [Reactive] private double _edgeGlowStrength = TopBarAnimationSettings.DefaultEdgeGlowStrength;
    public double MinEdgeGlowStrength => TopBarAnimationSettings.MinEdgeGlowStrength;
    public double MaxEdgeGlowStrength => TopBarAnimationSettings.MaxEdgeGlowStrength;

    [Reactive] private double _animationSpeed = TopBarAnimationSettings.DefaultAnimationSpeed;
    public double MinAnimationSpeed => TopBarAnimationSettings.MinAnimationSpeed;
    public double MaxAnimationSpeed => TopBarAnimationSettings.MaxAnimationSpeed;

    [Reactive] private double _waveAmplitude = TopBarAnimationSettings.DefaultWaveAmplitude;
    public double MinWaveAmplitude => TopBarAnimationSettings.MinWaveAmplitude;
    public double MaxWaveAmplitude => TopBarAnimationSettings.MaxWaveAmplitude;

    [Reactive] private double _waveFrequency = TopBarAnimationSettings.DefaultWaveFrequency;
    public double MinWaveFrequency => TopBarAnimationSettings.MinWaveFrequency;
    public double MaxWaveFrequency => TopBarAnimationSettings.MaxWaveFrequency;

    [Reactive] private double _waveDetail = TopBarAnimationSettings.DefaultWaveDetail;
    public double MinWaveDetail => TopBarAnimationSettings.MinWaveDetail;
    public double MaxWaveDetail => TopBarAnimationSettings.MaxWaveDetail;

    [Reactive] private double _ribbonThickness = TopBarAnimationSettings.DefaultRibbonThickness;
    public double MinRibbonThickness => TopBarAnimationSettings.MinRibbonThickness;
    public double MaxRibbonThickness => TopBarAnimationSettings.MaxRibbonThickness;

    [Reactive] private double _layerSpacing = TopBarAnimationSettings.DefaultLayerSpacing;
    public double MinLayerSpacing => TopBarAnimationSettings.MinLayerSpacing;
    public double MaxLayerSpacing => TopBarAnimationSettings.MaxLayerSpacing;

    [Reactive] private double _shadowStrength = TopBarAnimationSettings.DefaultShadowStrength;
    public double MinShadowStrength => TopBarAnimationSettings.MinShadowStrength;
    public double MaxShadowStrength => TopBarAnimationSettings.MaxShadowStrength;

    [Reactive] private double _edgeFadeWidth = TopBarAnimationSettings.DefaultEdgeFadeWidth;
    public double MinEdgeFadeWidth => TopBarAnimationSettings.MinEdgeFadeWidth;
    public double MaxEdgeFadeWidth => TopBarAnimationSettings.MaxEdgeFadeWidth;

    [Reactive] private double _edgeFadeStrength = TopBarAnimationSettings.DefaultEdgeFadeStrength;
    public double MinEdgeFadeStrength => TopBarAnimationSettings.MinEdgeFadeStrength;
    public double MaxEdgeFadeStrength => TopBarAnimationSettings.MaxEdgeFadeStrength;

    [Reactive] private double _parallaxStrength = TopBarAnimationSettings.DefaultParallaxStrength;
    public double MinParallaxStrength => TopBarAnimationSettings.MinParallaxStrength;
    public double MaxParallaxStrength => TopBarAnimationSettings.MaxParallaxStrength;

    [Reactive] private double _parallaxSpeed = TopBarAnimationSettings.DefaultParallaxSpeed;
    public double MinParallaxSpeed => TopBarAnimationSettings.MinParallaxSpeed;
    public double MaxParallaxSpeed => TopBarAnimationSettings.MaxParallaxSpeed;

    [Reactive] private double _sheenStrength = TopBarAnimationSettings.DefaultSheenStrength;
    public double MinSheenStrength => TopBarAnimationSettings.MinSheenStrength;
    public double MaxSheenStrength => TopBarAnimationSettings.MaxSheenStrength;

    [Reactive] private double _sheenWidth = TopBarAnimationSettings.DefaultSheenWidth;
    public double MinSheenWidth => TopBarAnimationSettings.MinSheenWidth;
    public double MaxSheenWidth => TopBarAnimationSettings.MaxSheenWidth;

    [Reactive] private double _sheenSpeed = TopBarAnimationSettings.DefaultSheenSpeed;
    public double MinSheenSpeed => TopBarAnimationSettings.MinSheenSpeed;
    public double MaxSheenSpeed => TopBarAnimationSettings.MaxSheenSpeed;

    [Reactive] private double _sheenFrequency = TopBarAnimationSettings.DefaultSheenFrequency;
    public double MinSheenFrequency => TopBarAnimationSettings.MinSheenFrequency;
    public double MaxSheenFrequency => TopBarAnimationSettings.MaxSheenFrequency;

    [Reactive] private double _etherealSpeed = TopBarAnimationSettings.DefaultEtherealSpeed;
    public double MinEtherealSpeed => TopBarAnimationSettings.MinEtherealSpeed;
    public double MaxEtherealSpeed => TopBarAnimationSettings.MaxEtherealSpeed;

    [Reactive] private double _etherealFlowSpeed = TopBarAnimationSettings.DefaultEtherealFlowSpeed;
    public double MinEtherealFlowSpeed => TopBarAnimationSettings.MinEtherealFlowSpeed;
    public double MaxEtherealFlowSpeed => TopBarAnimationSettings.MaxEtherealFlowSpeed;

    [Reactive] private double _etherealBrightness = TopBarAnimationSettings.DefaultEtherealBrightness;
    public double MinEtherealBrightness => TopBarAnimationSettings.MinEtherealBrightness;
    public double MaxEtherealBrightness => TopBarAnimationSettings.MaxEtherealBrightness;

    [Reactive] private double _etherealIterations = TopBarAnimationSettings.DefaultEtherealIterations;
    public double MinEtherealIterations => TopBarAnimationSettings.MinEtherealIterations;
    public double MaxEtherealIterations => TopBarAnimationSettings.MaxEtherealIterations;

    [Reactive] private double _etherealStepBase = TopBarAnimationSettings.DefaultEtherealStepBase;
    public double MinEtherealStepBase => TopBarAnimationSettings.MinEtherealStepBase;
    public double MaxEtherealStepBase => TopBarAnimationSettings.MaxEtherealStepBase;

    [Reactive] private double _etherealStepGrowth = TopBarAnimationSettings.DefaultEtherealStepGrowth;
    public double MinEtherealStepGrowth => TopBarAnimationSettings.MinEtherealStepGrowth;
    public double MaxEtherealStepGrowth => TopBarAnimationSettings.MaxEtherealStepGrowth;

    [Reactive] private double _etherealDetailStrength = TopBarAnimationSettings.DefaultEtherealDetailStrength;
    public double MinEtherealDetailStrength => TopBarAnimationSettings.MinEtherealDetailStrength;
    public double MaxEtherealDetailStrength => TopBarAnimationSettings.MaxEtherealDetailStrength;

    [Reactive] private double _etherealVerticalSquash = TopBarAnimationSettings.DefaultEtherealVerticalSquash;
    public double MinEtherealVerticalSquash => TopBarAnimationSettings.MinEtherealVerticalSquash;
    public double MaxEtherealVerticalSquash => TopBarAnimationSettings.MaxEtherealVerticalSquash;

    [Reactive] private double _etherealFalloff = TopBarAnimationSettings.DefaultEtherealFalloff;
    public double MinEtherealFalloff => TopBarAnimationSettings.MinEtherealFalloff;
    public double MaxEtherealFalloff => TopBarAnimationSettings.MaxEtherealFalloff;

    [Reactive] private double _etherealBandHeight = TopBarAnimationSettings.DefaultEtherealBandHeight;
    public double MinEtherealBandHeight => TopBarAnimationSettings.MinEtherealBandHeight;
    public double MaxEtherealBandHeight => TopBarAnimationSettings.MaxEtherealBandHeight;

    [Reactive] private double _etherealBandSoftness = TopBarAnimationSettings.DefaultEtherealBandSoftness;
    public double MinEtherealBandSoftness => TopBarAnimationSettings.MinEtherealBandSoftness;
    public double MaxEtherealBandSoftness => TopBarAnimationSettings.MaxEtherealBandSoftness;

    [Reactive] private double _etherealLightCenterX = TopBarAnimationSettings.DefaultEtherealLightCenterX;
    public double MinEtherealLightCenterX => TopBarAnimationSettings.MinEtherealLightCenterX;
    public double MaxEtherealLightCenterX => TopBarAnimationSettings.MaxEtherealLightCenterX;

    [Reactive] private double _etherealTintRed = TopBarAnimationSettings.DefaultEtherealTintRed;
    public double MinEtherealTintRed => TopBarAnimationSettings.MinEtherealTintRed;
    public double MaxEtherealTintRed => TopBarAnimationSettings.MaxEtherealTintRed;

    [Reactive] private double _etherealTintGreen = TopBarAnimationSettings.DefaultEtherealTintGreen;
    public double MinEtherealTintGreen => TopBarAnimationSettings.MinEtherealTintGreen;
    public double MaxEtherealTintGreen => TopBarAnimationSettings.MaxEtherealTintGreen;

    [Reactive] private double _etherealTintBlue = TopBarAnimationSettings.DefaultEtherealTintBlue;
    public double MinEtherealTintBlue => TopBarAnimationSettings.MinEtherealTintBlue;
    public double MaxEtherealTintBlue => TopBarAnimationSettings.MaxEtherealTintBlue;

    [Reactive] private int _flippingGlassOrbCount = TopBarAnimationSettings.DefaultFlippingGlassOrbCount;
    public int MinFlippingGlassOrbCount => TopBarAnimationSettings.MinFlippingGlassOrbCount;
    public int MaxFlippingGlassOrbCount => TopBarAnimationSettings.MaxFlippingGlassOrbCount;

    [Reactive] private double _flippingGlassZoom = TopBarAnimationSettings.DefaultFlippingGlassZoom;
    public double MinFlippingGlassZoom => TopBarAnimationSettings.MinFlippingGlassZoom;
    public double MaxFlippingGlassZoom => TopBarAnimationSettings.MaxFlippingGlassZoom;

    [Reactive] private double _flippingGlassAnimationSpeed = TopBarAnimationSettings.DefaultFlippingGlassAnimationSpeed;
    public double MinFlippingGlassAnimationSpeed => TopBarAnimationSettings.MinFlippingGlassAnimationSpeed;
    public double MaxFlippingGlassAnimationSpeed => TopBarAnimationSettings.MaxFlippingGlassAnimationSpeed;

    [Reactive] private double _flippingGlassShearStrength = TopBarAnimationSettings.DefaultFlippingGlassShearStrength;
    public double MinFlippingGlassShearStrength => TopBarAnimationSettings.MinFlippingGlassShearStrength;
    public double MaxFlippingGlassShearStrength => TopBarAnimationSettings.MaxFlippingGlassShearStrength;

    [Reactive] private double _flippingGlassWarpIndexDivisor = TopBarAnimationSettings.DefaultFlippingGlassWarpIndexDivisor;
    public double MinFlippingGlassWarpIndexDivisor => TopBarAnimationSettings.MinFlippingGlassWarpIndexDivisor;
    public double MaxFlippingGlassWarpIndexDivisor => TopBarAnimationSettings.MaxFlippingGlassWarpIndexDivisor;

    [Reactive] private double _flippingGlassWarpStrength = TopBarAnimationSettings.DefaultFlippingGlassWarpStrength;
    public double MinFlippingGlassWarpStrength => TopBarAnimationSettings.MinFlippingGlassWarpStrength;
    public double MaxFlippingGlassWarpStrength => TopBarAnimationSettings.MaxFlippingGlassWarpStrength;

    [Reactive] private double _flippingGlassWarpXFrequency = TopBarAnimationSettings.DefaultFlippingGlassWarpXFrequency;
    public double MinFlippingGlassWarpXFrequency => TopBarAnimationSettings.MinFlippingGlassWarpXFrequency;
    public double MaxFlippingGlassWarpXFrequency => TopBarAnimationSettings.MaxFlippingGlassWarpXFrequency;

    [Reactive] private double _flippingGlassWarpYFrequency = TopBarAnimationSettings.DefaultFlippingGlassWarpYFrequency;
    public double MinFlippingGlassWarpYFrequency => TopBarAnimationSettings.MinFlippingGlassWarpYFrequency;
    public double MaxFlippingGlassWarpYFrequency => TopBarAnimationSettings.MaxFlippingGlassWarpYFrequency;

    [Reactive] private double _flippingGlassWarpTimeDivisor = TopBarAnimationSettings.DefaultFlippingGlassWarpTimeDivisor;
    public double MinFlippingGlassWarpTimeDivisor => TopBarAnimationSettings.MinFlippingGlassWarpTimeDivisor;
    public double MaxFlippingGlassWarpTimeDivisor => TopBarAnimationSettings.MaxFlippingGlassWarpTimeDivisor;

    [Reactive] private double _flippingGlassOrbScale = TopBarAnimationSettings.DefaultFlippingGlassOrbScale;
    public double MinFlippingGlassOrbScale => TopBarAnimationSettings.MinFlippingGlassOrbScale;
    public double MaxFlippingGlassOrbScale => TopBarAnimationSettings.MaxFlippingGlassOrbScale;

    [Reactive] private double _flippingGlassOrbDepth = TopBarAnimationSettings.DefaultFlippingGlassOrbDepth;
    public double MinFlippingGlassOrbDepth => TopBarAnimationSettings.MinFlippingGlassOrbDepth;
    public double MaxFlippingGlassOrbDepth => TopBarAnimationSettings.MaxFlippingGlassOrbDepth;

    [Reactive] private double _flippingGlassPathMultiplier = TopBarAnimationSettings.DefaultFlippingGlassPathMultiplier;
    public double MinFlippingGlassPathMultiplier => TopBarAnimationSettings.MinFlippingGlassPathMultiplier;
    public double MaxFlippingGlassPathMultiplier => TopBarAnimationSettings.MaxFlippingGlassPathMultiplier;

    [Reactive] private double _flippingGlassPathFrequency = TopBarAnimationSettings.DefaultFlippingGlassPathFrequency;
    public double MinFlippingGlassPathFrequency => TopBarAnimationSettings.MinFlippingGlassPathFrequency;
    public double MaxFlippingGlassPathFrequency => TopBarAnimationSettings.MaxFlippingGlassPathFrequency;

    [Reactive] private double _flippingGlassPathYFrequency = TopBarAnimationSettings.DefaultFlippingGlassPathYFrequency;
    public double MinFlippingGlassPathYFrequency => TopBarAnimationSettings.MinFlippingGlassPathYFrequency;
    public double MaxFlippingGlassPathYFrequency => TopBarAnimationSettings.MaxFlippingGlassPathYFrequency;

    [Reactive] private double _flippingGlassFieldFrequency = TopBarAnimationSettings.DefaultFlippingGlassFieldFrequency;
    public double MinFlippingGlassFieldFrequency => TopBarAnimationSettings.MinFlippingGlassFieldFrequency;
    public double MaxFlippingGlassFieldFrequency => TopBarAnimationSettings.MaxFlippingGlassFieldFrequency;

    [Reactive] private double _flippingGlassPathTimeDivisor = TopBarAnimationSettings.DefaultFlippingGlassPathTimeDivisor;
    public double MinFlippingGlassPathTimeDivisor => TopBarAnimationSettings.MinFlippingGlassPathTimeDivisor;
    public double MaxFlippingGlassPathTimeDivisor => TopBarAnimationSettings.MaxFlippingGlassPathTimeDivisor;

    [Reactive] private double _flippingGlassColorPhase = TopBarAnimationSettings.DefaultFlippingGlassColorPhase;
    public double MinFlippingGlassColorPhase => TopBarAnimationSettings.MinFlippingGlassColorPhase;
    public double MaxFlippingGlassColorPhase => TopBarAnimationSettings.MaxFlippingGlassColorPhase;

    [Reactive] private double _flippingGlassColorCycle = TopBarAnimationSettings.DefaultFlippingGlassColorCycle;
    public double MinFlippingGlassColorCycle => TopBarAnimationSettings.MinFlippingGlassColorCycle;
    public double MaxFlippingGlassColorCycle => TopBarAnimationSettings.MaxFlippingGlassColorCycle;

    [Reactive] private double _flippingGlassColorSpread = TopBarAnimationSettings.DefaultFlippingGlassColorSpread;
    public double MinFlippingGlassColorSpread => TopBarAnimationSettings.MinFlippingGlassColorSpread;
    public double MaxFlippingGlassColorSpread => TopBarAnimationSettings.MaxFlippingGlassColorSpread;

    [Reactive] private double _flippingGlassColorAxisRed = TopBarAnimationSettings.DefaultFlippingGlassColorAxisRed;
    public double MinFlippingGlassColorAxis => TopBarAnimationSettings.MinFlippingGlassColorAxis;
    public double MaxFlippingGlassColorAxis => TopBarAnimationSettings.MaxFlippingGlassColorAxis;

    [Reactive] private double _flippingGlassColorAxisGreen = TopBarAnimationSettings.DefaultFlippingGlassColorAxisGreen;
    [Reactive] private double _flippingGlassColorAxisBlue = TopBarAnimationSettings.DefaultFlippingGlassColorAxisBlue;

    [Reactive] private double _flippingGlassBrightness = TopBarAnimationSettings.DefaultFlippingGlassBrightness;
    public double MinFlippingGlassBrightness => TopBarAnimationSettings.MinFlippingGlassBrightness;
    public double MaxFlippingGlassBrightness => TopBarAnimationSettings.MaxFlippingGlassBrightness;

    [Reactive] private double _flippingGlassGamma = TopBarAnimationSettings.DefaultFlippingGlassGamma;
    public double MinFlippingGlassGamma => TopBarAnimationSettings.MinFlippingGlassGamma;
    public double MaxFlippingGlassGamma => TopBarAnimationSettings.MaxFlippingGlassGamma;

    [Reactive] private double _flippingGlassRotation = TopBarAnimationSettings.DefaultFlippingGlassRotation;
    public double MinFlippingGlassRotation => TopBarAnimationSettings.MinFlippingGlassRotation;
    public double MaxFlippingGlassRotation => TopBarAnimationSettings.MaxFlippingGlassRotation;

    [Reactive] private double _flowCanvasSpeed = TopBarAnimationSettings.DefaultFlowCanvasSpeed;
    public double MinFlowCanvasSpeed => TopBarAnimationSettings.MinFlowCanvasSpeed;
    public double MaxFlowCanvasSpeed => TopBarAnimationSettings.MaxFlowCanvasSpeed;
    [Reactive] private int _flowCanvasRaySteps = TopBarAnimationSettings.DefaultFlowCanvasRaySteps;
    public int MinFlowCanvasRaySteps => TopBarAnimationSettings.MinFlowCanvasRaySteps;
    public int MaxFlowCanvasRaySteps => TopBarAnimationSettings.MaxFlowCanvasRaySteps;
    [Reactive] private int _flowCanvasTurbulenceSteps = TopBarAnimationSettings.DefaultFlowCanvasTurbulenceSteps;
    public int MinFlowCanvasTurbulenceSteps => TopBarAnimationSettings.MinFlowCanvasTurbulenceSteps;
    public int MaxFlowCanvasTurbulenceSteps => TopBarAnimationSettings.MaxFlowCanvasTurbulenceSteps;
    [Reactive] private double _flowCanvasTurbulenceStrength = TopBarAnimationSettings.DefaultFlowCanvasTurbulenceStrength;
    public double MinFlowCanvasTurbulenceStrength => TopBarAnimationSettings.MinFlowCanvasTurbulenceStrength;
    public double MaxFlowCanvasTurbulenceStrength => TopBarAnimationSettings.MaxFlowCanvasTurbulenceStrength;
    [Reactive] private double _flowCanvasBrightness = TopBarAnimationSettings.DefaultFlowCanvasBrightness;
    public double MinFlowCanvasBrightness => TopBarAnimationSettings.MinFlowCanvasBrightness;
    public double MaxFlowCanvasBrightness => TopBarAnimationSettings.MaxFlowCanvasBrightness;
    [Reactive] private double _flowCanvasBandHeight = TopBarAnimationSettings.DefaultFlowCanvasBandHeight;
    public double MinFlowCanvasBandHeight => TopBarAnimationSettings.MinFlowCanvasBandHeight;
    public double MaxFlowCanvasBandHeight => TopBarAnimationSettings.MaxFlowCanvasBandHeight;
    [Reactive] private double _flowCanvasBandSoftness = TopBarAnimationSettings.DefaultFlowCanvasBandSoftness;
    public double MinFlowCanvasBandSoftness => TopBarAnimationSettings.MinFlowCanvasBandSoftness;
    public double MaxFlowCanvasBandSoftness => TopBarAnimationSettings.MaxFlowCanvasBandSoftness;
    [Reactive] private double _flowCanvasHorizontalDetail = TopBarAnimationSettings.DefaultFlowCanvasHorizontalDetail;
    public double MinFlowCanvasHorizontalDetail => TopBarAnimationSettings.MinFlowCanvasHorizontalDetail;
    public double MaxFlowCanvasHorizontalDetail => TopBarAnimationSettings.MaxFlowCanvasHorizontalDetail;

    /// <summary>Generated parameters staged for the currently selected production shader.</summary>
    public ObservableCollection<ShaderParameterViewModel> GeneratedShaderParameters { get; } = [];

    /// <summary>Generated parameters grouped by authored shader metadata.</summary>
    public ObservableCollection<ShaderParameterGroupViewModel> GeneratedShaderParameterGroups { get; } = [];

    /// <summary>Restores every generated parameter for the selected shader to its authored default.</summary>
    [ReactiveCommand]
    private void ResetAllGeneratedShaderParameters()
    {
        _isApplyingAnimationSnapshot = true;
        try
        {
            foreach (ShaderParameterViewModel parameter in GeneratedShaderParameters)
            {
                parameter.Value = parameter.Definition.DefaultValue;
            }
        }
        finally
        {
            _isApplyingAnimationSnapshot = false;
        }

        ApplyTopBarAnimation();
        UpdateHasChanges();
    }

    private void CaptureOriginalAnimationSettings(TopBarAnimationSettings settings)
    {
        _originalAnimationPattern = settings.Pattern;
        _originalRibbonCount = settings.RibbonCount;
        _originalEdgeGlowStrength = settings.EdgeGlowStrength;
        _originalAnimationSpeed = settings.AnimationSpeed;
        _originalWaveAmplitude = settings.WaveAmplitude;
        _originalWaveFrequency = settings.WaveFrequency;
        _originalWaveDetail = settings.WaveDetail;
        _originalRibbonThickness = settings.RibbonThickness;
        _originalLayerSpacing = settings.LayerSpacing;
        _originalShadowStrength = settings.ShadowStrength;
        _originalEdgeFadeWidth = settings.EdgeFadeWidth;
        _originalEdgeFadeStrength = settings.EdgeFadeStrength;
        _originalParallaxStrength = settings.ParallaxStrength;
        _originalParallaxSpeed = settings.ParallaxSpeed;
        _originalSheenStrength = settings.SheenStrength;
        _originalSheenWidth = settings.SheenWidth;
        _originalSheenSpeed = settings.SheenSpeed;
        _originalSheenFrequency = settings.SheenFrequency;
        _originalEtherealSpeed = settings.EtherealSpeed;
        _originalEtherealFlowSpeed = settings.EtherealFlowSpeed;
        _originalEtherealBrightness = settings.EtherealBrightness;
        _originalEtherealIterations = settings.EtherealIterations;
        _originalEtherealStepBase = settings.EtherealStepBase;
        _originalEtherealStepGrowth = settings.EtherealStepGrowth;
        _originalEtherealDetailStrength = settings.EtherealDetailStrength;
        _originalEtherealVerticalSquash = settings.EtherealVerticalSquash;
        _originalEtherealFalloff = settings.EtherealFalloff;
        _originalEtherealBandHeight = settings.EtherealBandHeight;
        _originalEtherealBandSoftness = settings.EtherealBandSoftness;
        _originalEtherealLightCenterX = settings.EtherealLightCenterX;
        _originalEtherealTintRed = settings.EtherealTintRed;
        _originalEtherealTintGreen = settings.EtherealTintGreen;
        _originalEtherealTintBlue = settings.EtherealTintBlue;
        _originalFlippingGlassOrbCount = settings.FlippingGlassOrbCount;
        _originalFlippingGlassZoom = settings.FlippingGlassZoom;
        _originalFlippingGlassAnimationSpeed = settings.FlippingGlassAnimationSpeed;
        _originalFlippingGlassShearStrength = settings.FlippingGlassShearStrength;
        _originalFlippingGlassWarpIndexDivisor = settings.FlippingGlassWarpIndexDivisor;
        _originalFlippingGlassWarpStrength = settings.FlippingGlassWarpStrength;
        _originalFlippingGlassWarpXFrequency = settings.FlippingGlassWarpXFrequency;
        _originalFlippingGlassWarpYFrequency = settings.FlippingGlassWarpYFrequency;
        _originalFlippingGlassWarpTimeDivisor = settings.FlippingGlassWarpTimeDivisor;
        _originalFlippingGlassOrbScale = settings.FlippingGlassOrbScale;
        _originalFlippingGlassOrbDepth = settings.FlippingGlassOrbDepth;
        _originalFlippingGlassPathMultiplier = settings.FlippingGlassPathMultiplier;
        _originalFlippingGlassPathFrequency = settings.FlippingGlassPathFrequency;
        _originalFlippingGlassPathYFrequency = settings.FlippingGlassPathYFrequency;
        _originalFlippingGlassFieldFrequency = settings.FlippingGlassFieldFrequency;
        _originalFlippingGlassPathTimeDivisor = settings.FlippingGlassPathTimeDivisor;
        _originalFlippingGlassColorPhase = settings.FlippingGlassColorPhase;
        _originalFlippingGlassColorCycle = settings.FlippingGlassColorCycle;
        _originalFlippingGlassColorSpread = settings.FlippingGlassColorSpread;
        _originalFlippingGlassColorAxisRed = settings.FlippingGlassColorAxisRed;
        _originalFlippingGlassColorAxisGreen = settings.FlippingGlassColorAxisGreen;
        _originalFlippingGlassColorAxisBlue = settings.FlippingGlassColorAxisBlue;
        _originalFlippingGlassBrightness = settings.FlippingGlassBrightness;
        _originalFlippingGlassGamma = settings.FlippingGlassGamma;
        _originalFlippingGlassRotation = settings.FlippingGlassRotation;
        _originalFlowCanvasSpeed = settings.FlowCanvasSpeed;
        _originalFlowCanvasRaySteps = settings.FlowCanvasRaySteps;
        _originalFlowCanvasTurbulenceSteps = settings.FlowCanvasTurbulenceSteps;
        _originalFlowCanvasTurbulenceStrength = settings.FlowCanvasTurbulenceStrength;
        _originalFlowCanvasBrightness = settings.FlowCanvasBrightness;
        _originalFlowCanvasBandHeight = settings.FlowCanvasBandHeight;
        _originalFlowCanvasBandSoftness = settings.FlowCanvasBandSoftness;
        _originalFlowCanvasHorizontalDetail = settings.FlowCanvasHorizontalDetail;
        _originalShaderUniformValues = new Dictionary<string, double>(settings.ShaderUniformValues, StringComparer.Ordinal);
    }

    private void LoadAnimationSettings(TopBarAnimationSettings settings)
    {
        SelectedAnimationPattern = AnimationPatternOptions.FirstOrDefault(t => t.Pattern == settings.Pattern)
                                   ?? AnimationPatternOptions.First(t => t.Pattern == TopBarAnimationSettings.DefaultPattern);
        RibbonCount = settings.RibbonCount;
        EdgeGlowStrength = settings.EdgeGlowStrength;
        AnimationSpeed = settings.AnimationSpeed;
        WaveAmplitude = settings.WaveAmplitude;
        WaveFrequency = settings.WaveFrequency;
        WaveDetail = settings.WaveDetail;
        RibbonThickness = settings.RibbonThickness;
        LayerSpacing = settings.LayerSpacing;
        ShadowStrength = settings.ShadowStrength;
        EdgeFadeWidth = settings.EdgeFadeWidth;
        EdgeFadeStrength = settings.EdgeFadeStrength;
        ParallaxStrength = settings.ParallaxStrength;
        ParallaxSpeed = settings.ParallaxSpeed;
        SheenStrength = settings.SheenStrength;
        SheenWidth = settings.SheenWidth;
        SheenSpeed = settings.SheenSpeed;
        SheenFrequency = settings.SheenFrequency;
        EtherealSpeed = settings.EtherealSpeed;
        EtherealFlowSpeed = settings.EtherealFlowSpeed;
        EtherealBrightness = settings.EtherealBrightness;
        EtherealIterations = settings.EtherealIterations;
        EtherealStepBase = settings.EtherealStepBase;
        EtherealStepGrowth = settings.EtherealStepGrowth;
        EtherealDetailStrength = settings.EtherealDetailStrength;
        EtherealVerticalSquash = settings.EtherealVerticalSquash;
        EtherealFalloff = settings.EtherealFalloff;
        EtherealBandHeight = settings.EtherealBandHeight;
        EtherealBandSoftness = settings.EtherealBandSoftness;
        EtherealLightCenterX = settings.EtherealLightCenterX;
        EtherealTintRed = settings.EtherealTintRed;
        EtherealTintGreen = settings.EtherealTintGreen;
        EtherealTintBlue = settings.EtherealTintBlue;
        FlippingGlassOrbCount = settings.FlippingGlassOrbCount;
        FlippingGlassZoom = settings.FlippingGlassZoom;
        FlippingGlassAnimationSpeed = settings.FlippingGlassAnimationSpeed;
        FlippingGlassShearStrength = settings.FlippingGlassShearStrength;
        FlippingGlassWarpIndexDivisor = settings.FlippingGlassWarpIndexDivisor;
        FlippingGlassWarpStrength = settings.FlippingGlassWarpStrength;
        FlippingGlassWarpXFrequency = settings.FlippingGlassWarpXFrequency;
        FlippingGlassWarpYFrequency = settings.FlippingGlassWarpYFrequency;
        FlippingGlassWarpTimeDivisor = settings.FlippingGlassWarpTimeDivisor;
        FlippingGlassOrbScale = settings.FlippingGlassOrbScale;
        FlippingGlassOrbDepth = settings.FlippingGlassOrbDepth;
        FlippingGlassPathMultiplier = settings.FlippingGlassPathMultiplier;
        FlippingGlassPathFrequency = settings.FlippingGlassPathFrequency;
        FlippingGlassPathYFrequency = settings.FlippingGlassPathYFrequency;
        FlippingGlassFieldFrequency = settings.FlippingGlassFieldFrequency;
        FlippingGlassPathTimeDivisor = settings.FlippingGlassPathTimeDivisor;
        FlippingGlassColorPhase = settings.FlippingGlassColorPhase;
        FlippingGlassColorCycle = settings.FlippingGlassColorCycle;
        FlippingGlassColorSpread = settings.FlippingGlassColorSpread;
        FlippingGlassColorAxisRed = settings.FlippingGlassColorAxisRed;
        FlippingGlassColorAxisGreen = settings.FlippingGlassColorAxisGreen;
        FlippingGlassColorAxisBlue = settings.FlippingGlassColorAxisBlue;
        FlippingGlassBrightness = settings.FlippingGlassBrightness;
        FlippingGlassGamma = settings.FlippingGlassGamma;
        FlippingGlassRotation = settings.FlippingGlassRotation;
        FlowCanvasSpeed = settings.FlowCanvasSpeed;
        FlowCanvasRaySteps = settings.FlowCanvasRaySteps;
        FlowCanvasTurbulenceSteps = settings.FlowCanvasTurbulenceSteps;
        FlowCanvasTurbulenceStrength = settings.FlowCanvasTurbulenceStrength;
        FlowCanvasBrightness = settings.FlowCanvasBrightness;
        FlowCanvasBandHeight = settings.FlowCanvasBandHeight;
        FlowCanvasBandSoftness = settings.FlowCanvasBandSoftness;
        FlowCanvasHorizontalDetail = settings.FlowCanvasHorizontalDetail;
        LoadGeneratedShaderParameters(settings);
    }

    private void SubscribeAnimationSettingsChanges()
    {
        this.WhenAnyValue(x => x.SelectedAnimationPattern)
            .Skip(1)
            .Subscribe(_ =>
            {
                if (_isApplyingAnimationSnapshot)
                {
                    return;
                }

                this.RaisePropertyChanged(nameof(IsRibbonPatternSelected));
                this.RaisePropertyChanged(nameof(IsLegacyRibbonPatternSelected));
                this.RaisePropertyChanged(nameof(IsEtherealPatternSelected));
                this.RaisePropertyChanged(nameof(IsLegacyEtherealPatternSelected));
                this.RaisePropertyChanged(nameof(IsFlippingGlassPatternSelected));
                this.RaisePropertyChanged(nameof(IsLegacyFlippingGlassPatternSelected));
                this.RaisePropertyChanged(nameof(IsFlagellumVoidPatternSelected));
                this.RaisePropertyChanged(nameof(IsGeneratedShaderPatternSelected));
                this.RaisePropertyChanged(nameof(IsNoAnimationPatternSelected));
                LoadGeneratedShaderParameters(_userSettings.TopBarAnimation);
                SubscribeGeneratedShaderParameterChanges();
                ApplyTopBarAnimation();
                UpdateHasChanges();
            });

        SubscribeGeneratedShaderParameterChanges();

        Observable.Merge(
                this.WhenAnyValue(x => x.RibbonCount).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EdgeGlowStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.AnimationSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.WaveAmplitude).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.WaveFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.WaveDetail).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.RibbonThickness).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.LayerSpacing).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.ShadowStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EdgeFadeWidth).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EdgeFadeStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.ParallaxStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.ParallaxSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenWidth).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealFlowSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealBrightness).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealIterations).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealStepBase).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealStepGrowth).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealDetailStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealVerticalSquash).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealFalloff).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealBandHeight).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealBandSoftness).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealLightCenterX).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealTintRed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealTintGreen).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EtherealTintBlue).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassOrbCount).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassZoom).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassAnimationSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassShearStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassWarpIndexDivisor).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassWarpStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassWarpXFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassWarpYFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassWarpTimeDivisor).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassOrbScale).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassOrbDepth).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassPathMultiplier).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassPathFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassPathYFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassFieldFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassPathTimeDivisor).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassColorPhase).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassColorCycle).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassColorSpread).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassColorAxisRed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassColorAxisGreen).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassColorAxisBlue).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassBrightness).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassGamma).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlippingGlassRotation).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasRaySteps).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasTurbulenceSteps).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasTurbulenceStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasBrightness).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasBandHeight).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasBandSoftness).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.FlowCanvasHorizontalDetail).Select(_ => Unit.Default))
            .Subscribe(_ =>
            {
                if (_isApplyingAnimationSnapshot)
                {
                    return;
                }

                ApplyTopBarAnimation();
                UpdateHasChanges();
            });
    }

    private bool HasAnimationChanges()
    {
        return (SelectedAnimationPattern?.Pattern != _originalAnimationPattern) ||
               HasGeneratedShaderChanges() ||
               (RibbonCount != _originalRibbonCount) ||
               HasChanged(EdgeGlowStrength, _originalEdgeGlowStrength) ||
               HasChanged(AnimationSpeed, _originalAnimationSpeed) ||
               HasChanged(WaveAmplitude, _originalWaveAmplitude) ||
               HasChanged(WaveFrequency, _originalWaveFrequency) ||
               HasChanged(WaveDetail, _originalWaveDetail) ||
               HasChanged(RibbonThickness, _originalRibbonThickness) ||
               HasChanged(LayerSpacing, _originalLayerSpacing) ||
               HasChanged(ShadowStrength, _originalShadowStrength) ||
               HasChanged(EdgeFadeWidth, _originalEdgeFadeWidth) ||
               HasChanged(EdgeFadeStrength, _originalEdgeFadeStrength) ||
               HasChanged(ParallaxStrength, _originalParallaxStrength) ||
               HasChanged(ParallaxSpeed, _originalParallaxSpeed) ||
               HasChanged(SheenStrength, _originalSheenStrength) ||
               HasChanged(SheenWidth, _originalSheenWidth) ||
               HasChanged(SheenSpeed, _originalSheenSpeed) ||
               HasChanged(SheenFrequency, _originalSheenFrequency) ||
               HasChanged(EtherealSpeed, _originalEtherealSpeed) ||
               HasChanged(EtherealFlowSpeed, _originalEtherealFlowSpeed) ||
               HasChanged(EtherealBrightness, _originalEtherealBrightness) ||
               HasChanged(EtherealIterations, _originalEtherealIterations) ||
               HasChanged(EtherealStepBase, _originalEtherealStepBase) ||
               HasChanged(EtherealStepGrowth, _originalEtherealStepGrowth) ||
               HasChanged(EtherealDetailStrength, _originalEtherealDetailStrength) ||
               HasChanged(EtherealVerticalSquash, _originalEtherealVerticalSquash) ||
               HasChanged(EtherealFalloff, _originalEtherealFalloff) ||
               HasChanged(EtherealBandHeight, _originalEtherealBandHeight) ||
               HasChanged(EtherealBandSoftness, _originalEtherealBandSoftness) ||
               HasChanged(EtherealLightCenterX, _originalEtherealLightCenterX) ||
               HasChanged(EtherealTintRed, _originalEtherealTintRed) ||
               HasChanged(EtherealTintGreen, _originalEtherealTintGreen) ||
               HasChanged(EtherealTintBlue, _originalEtherealTintBlue) ||
               (FlippingGlassOrbCount != _originalFlippingGlassOrbCount) ||
               HasChanged(FlippingGlassZoom, _originalFlippingGlassZoom) ||
               HasChanged(FlippingGlassAnimationSpeed, _originalFlippingGlassAnimationSpeed) ||
               HasChanged(FlippingGlassShearStrength, _originalFlippingGlassShearStrength) ||
               HasChanged(FlippingGlassWarpIndexDivisor, _originalFlippingGlassWarpIndexDivisor) ||
               HasChanged(FlippingGlassWarpStrength, _originalFlippingGlassWarpStrength) ||
               HasChanged(FlippingGlassWarpXFrequency, _originalFlippingGlassWarpXFrequency) ||
               HasChanged(FlippingGlassWarpYFrequency, _originalFlippingGlassWarpYFrequency) ||
               HasChanged(FlippingGlassWarpTimeDivisor, _originalFlippingGlassWarpTimeDivisor) ||
               HasChanged(FlippingGlassOrbScale, _originalFlippingGlassOrbScale) ||
               HasChanged(FlippingGlassOrbDepth, _originalFlippingGlassOrbDepth) ||
               HasChanged(FlippingGlassPathMultiplier, _originalFlippingGlassPathMultiplier) ||
               HasChanged(FlippingGlassPathFrequency, _originalFlippingGlassPathFrequency) ||
               HasChanged(FlippingGlassPathYFrequency, _originalFlippingGlassPathYFrequency) ||
               HasChanged(FlippingGlassFieldFrequency, _originalFlippingGlassFieldFrequency) ||
               HasChanged(FlippingGlassPathTimeDivisor, _originalFlippingGlassPathTimeDivisor) ||
               HasChanged(FlippingGlassColorPhase, _originalFlippingGlassColorPhase) ||
               HasChanged(FlippingGlassColorCycle, _originalFlippingGlassColorCycle) ||
               HasChanged(FlippingGlassColorSpread, _originalFlippingGlassColorSpread) ||
               HasChanged(FlippingGlassColorAxisRed, _originalFlippingGlassColorAxisRed) ||
               HasChanged(FlippingGlassColorAxisGreen, _originalFlippingGlassColorAxisGreen) ||
               HasChanged(FlippingGlassColorAxisBlue, _originalFlippingGlassColorAxisBlue) ||
               HasChanged(FlippingGlassBrightness, _originalFlippingGlassBrightness) ||
               HasChanged(FlippingGlassGamma, _originalFlippingGlassGamma) ||
               HasChanged(FlippingGlassRotation, _originalFlippingGlassRotation) ||
               HasChanged(FlowCanvasSpeed, _originalFlowCanvasSpeed) ||
               (FlowCanvasRaySteps != _originalFlowCanvasRaySteps) ||
               (FlowCanvasTurbulenceSteps != _originalFlowCanvasTurbulenceSteps) ||
               HasChanged(FlowCanvasTurbulenceStrength, _originalFlowCanvasTurbulenceStrength) ||
               HasChanged(FlowCanvasBrightness, _originalFlowCanvasBrightness) ||
               HasChanged(FlowCanvasBandHeight, _originalFlowCanvasBandHeight) ||
               HasChanged(FlowCanvasBandSoftness, _originalFlowCanvasBandSoftness) ||
               HasChanged(FlowCanvasHorizontalDetail, _originalFlowCanvasHorizontalDetail);
    }

    private void ApplyTopBarAnimation()
    {
        TopBarAnimationSettings settings = _userSettings.TopBarAnimation;
        settings.Pattern = SelectedAnimationPattern?.Pattern ?? TopBarAnimationSettings.DefaultPattern;
        settings.RibbonCount = Math.Clamp(RibbonCount, TopBarAnimationSettings.MinRibbonCount, TopBarAnimationSettings.MaxRibbonCount);
        settings.EdgeGlowStrength = Math.Clamp(EdgeGlowStrength, TopBarAnimationSettings.MinEdgeGlowStrength, TopBarAnimationSettings.MaxEdgeGlowStrength);
        settings.AnimationSpeed = Math.Clamp(AnimationSpeed, TopBarAnimationSettings.MinAnimationSpeed, TopBarAnimationSettings.MaxAnimationSpeed);
        settings.WaveAmplitude = Math.Clamp(WaveAmplitude, TopBarAnimationSettings.MinWaveAmplitude, TopBarAnimationSettings.MaxWaveAmplitude);
        settings.WaveFrequency = Math.Clamp(WaveFrequency, TopBarAnimationSettings.MinWaveFrequency, TopBarAnimationSettings.MaxWaveFrequency);
        settings.WaveDetail = Math.Clamp(WaveDetail, TopBarAnimationSettings.MinWaveDetail, TopBarAnimationSettings.MaxWaveDetail);
        settings.RibbonThickness = Math.Clamp(RibbonThickness, TopBarAnimationSettings.MinRibbonThickness, TopBarAnimationSettings.MaxRibbonThickness);
        settings.LayerSpacing = Math.Clamp(LayerSpacing, TopBarAnimationSettings.MinLayerSpacing, TopBarAnimationSettings.MaxLayerSpacing);
        settings.ShadowStrength = Math.Clamp(ShadowStrength, TopBarAnimationSettings.MinShadowStrength, TopBarAnimationSettings.MaxShadowStrength);
        settings.EdgeFadeWidth = Math.Clamp(EdgeFadeWidth, TopBarAnimationSettings.MinEdgeFadeWidth, TopBarAnimationSettings.MaxEdgeFadeWidth);
        settings.EdgeFadeStrength = Math.Clamp(EdgeFadeStrength, TopBarAnimationSettings.MinEdgeFadeStrength, TopBarAnimationSettings.MaxEdgeFadeStrength);
        settings.ParallaxStrength = Math.Clamp(ParallaxStrength, TopBarAnimationSettings.MinParallaxStrength, TopBarAnimationSettings.MaxParallaxStrength);
        settings.ParallaxSpeed = Math.Clamp(ParallaxSpeed, TopBarAnimationSettings.MinParallaxSpeed, TopBarAnimationSettings.MaxParallaxSpeed);
        settings.SheenStrength = Math.Clamp(SheenStrength, TopBarAnimationSettings.MinSheenStrength, TopBarAnimationSettings.MaxSheenStrength);
        settings.SheenWidth = Math.Clamp(SheenWidth, TopBarAnimationSettings.MinSheenWidth, TopBarAnimationSettings.MaxSheenWidth);
        settings.SheenSpeed = Math.Clamp(SheenSpeed, TopBarAnimationSettings.MinSheenSpeed, TopBarAnimationSettings.MaxSheenSpeed);
        settings.SheenFrequency = Math.Clamp(SheenFrequency, TopBarAnimationSettings.MinSheenFrequency, TopBarAnimationSettings.MaxSheenFrequency);
        settings.EtherealSpeed = Math.Clamp(EtherealSpeed, TopBarAnimationSettings.MinEtherealSpeed, TopBarAnimationSettings.MaxEtherealSpeed);
        settings.EtherealFlowSpeed = Math.Clamp(EtherealFlowSpeed, TopBarAnimationSettings.MinEtherealFlowSpeed, TopBarAnimationSettings.MaxEtherealFlowSpeed);
        settings.EtherealBrightness = Math.Clamp(EtherealBrightness, TopBarAnimationSettings.MinEtherealBrightness, TopBarAnimationSettings.MaxEtherealBrightness);
        settings.EtherealIterations = Math.Clamp(EtherealIterations, TopBarAnimationSettings.MinEtherealIterations, TopBarAnimationSettings.MaxEtherealIterations);
        settings.EtherealStepBase = Math.Clamp(EtherealStepBase, TopBarAnimationSettings.MinEtherealStepBase, TopBarAnimationSettings.MaxEtherealStepBase);
        settings.EtherealStepGrowth = Math.Clamp(EtherealStepGrowth, TopBarAnimationSettings.MinEtherealStepGrowth, TopBarAnimationSettings.MaxEtherealStepGrowth);
        settings.EtherealDetailStrength = Math.Clamp(EtherealDetailStrength, TopBarAnimationSettings.MinEtherealDetailStrength, TopBarAnimationSettings.MaxEtherealDetailStrength);
        settings.EtherealVerticalSquash = Math.Clamp(EtherealVerticalSquash, TopBarAnimationSettings.MinEtherealVerticalSquash, TopBarAnimationSettings.MaxEtherealVerticalSquash);
        settings.EtherealFalloff = Math.Clamp(EtherealFalloff, TopBarAnimationSettings.MinEtherealFalloff, TopBarAnimationSettings.MaxEtherealFalloff);
        settings.EtherealBandHeight = Math.Clamp(EtherealBandHeight, TopBarAnimationSettings.MinEtherealBandHeight, TopBarAnimationSettings.MaxEtherealBandHeight);
        settings.EtherealBandSoftness = Math.Clamp(EtherealBandSoftness, TopBarAnimationSettings.MinEtherealBandSoftness, TopBarAnimationSettings.MaxEtherealBandSoftness);
        settings.EtherealLightCenterX = Math.Clamp(EtherealLightCenterX, TopBarAnimationSettings.MinEtherealLightCenterX, TopBarAnimationSettings.MaxEtherealLightCenterX);
        settings.EtherealTintRed = Math.Clamp(EtherealTintRed, TopBarAnimationSettings.MinEtherealTintRed, TopBarAnimationSettings.MaxEtherealTintRed);
        settings.EtherealTintGreen = Math.Clamp(EtherealTintGreen, TopBarAnimationSettings.MinEtherealTintGreen, TopBarAnimationSettings.MaxEtherealTintGreen);
        settings.EtherealTintBlue = Math.Clamp(EtherealTintBlue, TopBarAnimationSettings.MinEtherealTintBlue, TopBarAnimationSettings.MaxEtherealTintBlue);
        settings.FlippingGlassOrbCount = Math.Clamp(FlippingGlassOrbCount, TopBarAnimationSettings.MinFlippingGlassOrbCount, TopBarAnimationSettings.MaxFlippingGlassOrbCount);
        settings.FlippingGlassZoom = Math.Clamp(FlippingGlassZoom, TopBarAnimationSettings.MinFlippingGlassZoom, TopBarAnimationSettings.MaxFlippingGlassZoom);
        settings.FlippingGlassAnimationSpeed = Math.Clamp(FlippingGlassAnimationSpeed, TopBarAnimationSettings.MinFlippingGlassAnimationSpeed, TopBarAnimationSettings.MaxFlippingGlassAnimationSpeed);
        settings.FlippingGlassShearStrength = Math.Clamp(FlippingGlassShearStrength, TopBarAnimationSettings.MinFlippingGlassShearStrength, TopBarAnimationSettings.MaxFlippingGlassShearStrength);
        settings.FlippingGlassWarpIndexDivisor = Math.Clamp(FlippingGlassWarpIndexDivisor, TopBarAnimationSettings.MinFlippingGlassWarpIndexDivisor, TopBarAnimationSettings.MaxFlippingGlassWarpIndexDivisor);
        settings.FlippingGlassWarpStrength = Math.Clamp(FlippingGlassWarpStrength, TopBarAnimationSettings.MinFlippingGlassWarpStrength, TopBarAnimationSettings.MaxFlippingGlassWarpStrength);
        settings.FlippingGlassWarpXFrequency = Math.Clamp(FlippingGlassWarpXFrequency, TopBarAnimationSettings.MinFlippingGlassWarpXFrequency, TopBarAnimationSettings.MaxFlippingGlassWarpXFrequency);
        settings.FlippingGlassWarpYFrequency = Math.Clamp(FlippingGlassWarpYFrequency, TopBarAnimationSettings.MinFlippingGlassWarpYFrequency, TopBarAnimationSettings.MaxFlippingGlassWarpYFrequency);
        settings.FlippingGlassWarpTimeDivisor = Math.Clamp(FlippingGlassWarpTimeDivisor, TopBarAnimationSettings.MinFlippingGlassWarpTimeDivisor, TopBarAnimationSettings.MaxFlippingGlassWarpTimeDivisor);
        settings.FlippingGlassOrbScale = Math.Clamp(FlippingGlassOrbScale, TopBarAnimationSettings.MinFlippingGlassOrbScale, TopBarAnimationSettings.MaxFlippingGlassOrbScale);
        settings.FlippingGlassOrbDepth = Math.Clamp(FlippingGlassOrbDepth, TopBarAnimationSettings.MinFlippingGlassOrbDepth, TopBarAnimationSettings.MaxFlippingGlassOrbDepth);
        settings.FlippingGlassPathMultiplier = Math.Clamp(FlippingGlassPathMultiplier, TopBarAnimationSettings.MinFlippingGlassPathMultiplier, TopBarAnimationSettings.MaxFlippingGlassPathMultiplier);
        settings.FlippingGlassPathFrequency = Math.Clamp(FlippingGlassPathFrequency, TopBarAnimationSettings.MinFlippingGlassPathFrequency, TopBarAnimationSettings.MaxFlippingGlassPathFrequency);
        settings.FlippingGlassPathYFrequency = Math.Clamp(FlippingGlassPathYFrequency, TopBarAnimationSettings.MinFlippingGlassPathYFrequency, TopBarAnimationSettings.MaxFlippingGlassPathYFrequency);
        settings.FlippingGlassFieldFrequency = Math.Clamp(FlippingGlassFieldFrequency, TopBarAnimationSettings.MinFlippingGlassFieldFrequency, TopBarAnimationSettings.MaxFlippingGlassFieldFrequency);
        settings.FlippingGlassPathTimeDivisor = Math.Clamp(FlippingGlassPathTimeDivisor, TopBarAnimationSettings.MinFlippingGlassPathTimeDivisor, TopBarAnimationSettings.MaxFlippingGlassPathTimeDivisor);
        settings.FlippingGlassColorPhase = Math.Clamp(FlippingGlassColorPhase, TopBarAnimationSettings.MinFlippingGlassColorPhase, TopBarAnimationSettings.MaxFlippingGlassColorPhase);
        settings.FlippingGlassColorCycle = Math.Clamp(FlippingGlassColorCycle, TopBarAnimationSettings.MinFlippingGlassColorCycle, TopBarAnimationSettings.MaxFlippingGlassColorCycle);
        settings.FlippingGlassColorSpread = Math.Clamp(FlippingGlassColorSpread, TopBarAnimationSettings.MinFlippingGlassColorSpread, TopBarAnimationSettings.MaxFlippingGlassColorSpread);
        settings.FlippingGlassColorAxisRed = Math.Clamp(FlippingGlassColorAxisRed, TopBarAnimationSettings.MinFlippingGlassColorAxis, TopBarAnimationSettings.MaxFlippingGlassColorAxis);
        settings.FlippingGlassColorAxisGreen = Math.Clamp(FlippingGlassColorAxisGreen, TopBarAnimationSettings.MinFlippingGlassColorAxis, TopBarAnimationSettings.MaxFlippingGlassColorAxis);
        settings.FlippingGlassColorAxisBlue = Math.Clamp(FlippingGlassColorAxisBlue, TopBarAnimationSettings.MinFlippingGlassColorAxis, TopBarAnimationSettings.MaxFlippingGlassColorAxis);
        settings.FlippingGlassBrightness = Math.Clamp(FlippingGlassBrightness, TopBarAnimationSettings.MinFlippingGlassBrightness, TopBarAnimationSettings.MaxFlippingGlassBrightness);
        settings.FlippingGlassGamma = Math.Clamp(FlippingGlassGamma, TopBarAnimationSettings.MinFlippingGlassGamma, TopBarAnimationSettings.MaxFlippingGlassGamma);
        settings.FlippingGlassRotation = Math.Clamp(FlippingGlassRotation, TopBarAnimationSettings.MinFlippingGlassRotation, TopBarAnimationSettings.MaxFlippingGlassRotation);
        settings.FlowCanvasSpeed = Math.Clamp(FlowCanvasSpeed, TopBarAnimationSettings.MinFlowCanvasSpeed, TopBarAnimationSettings.MaxFlowCanvasSpeed);
        settings.FlowCanvasRaySteps = Math.Clamp(FlowCanvasRaySteps, TopBarAnimationSettings.MinFlowCanvasRaySteps, TopBarAnimationSettings.MaxFlowCanvasRaySteps);
        settings.FlowCanvasTurbulenceSteps = Math.Clamp(FlowCanvasTurbulenceSteps, TopBarAnimationSettings.MinFlowCanvasTurbulenceSteps, TopBarAnimationSettings.MaxFlowCanvasTurbulenceSteps);
        settings.FlowCanvasTurbulenceStrength = Math.Clamp(FlowCanvasTurbulenceStrength, TopBarAnimationSettings.MinFlowCanvasTurbulenceStrength, TopBarAnimationSettings.MaxFlowCanvasTurbulenceStrength);
        settings.FlowCanvasBrightness = Math.Clamp(FlowCanvasBrightness, TopBarAnimationSettings.MinFlowCanvasBrightness, TopBarAnimationSettings.MaxFlowCanvasBrightness);
        settings.FlowCanvasBandHeight = Math.Clamp(FlowCanvasBandHeight, TopBarAnimationSettings.MinFlowCanvasBandHeight, TopBarAnimationSettings.MaxFlowCanvasBandHeight);
        settings.FlowCanvasBandSoftness = Math.Clamp(FlowCanvasBandSoftness, TopBarAnimationSettings.MinFlowCanvasBandSoftness, TopBarAnimationSettings.MaxFlowCanvasBandSoftness);
        settings.FlowCanvasHorizontalDetail = Math.Clamp(FlowCanvasHorizontalDetail, TopBarAnimationSettings.MinFlowCanvasHorizontalDetail, TopBarAnimationSettings.MaxFlowCanvasHorizontalDetail);
        ShaderDefinition? definition = GetSelectedShaderDefinition();
        if (definition is not null)
        {
            double[] generatedValues = GeneratedShaderParameters.Select(parameter => parameter.Value).ToArray();
            settings.SetShaderUniformValues(definition.Id, definition.Uniforms, generatedValues);
        }
    }

    private void CommitOriginalAnimationSettings()
    {
        ApplyTopBarAnimation();
        CaptureOriginalAnimationSettings(_userSettings.TopBarAnimation);
    }

    private void RestoreOriginalAnimationSettings()
    {
        _userSettings.TopBarAnimation.ShaderUniformValues =
            new Dictionary<string, double>(_originalShaderUniformValues, StringComparer.Ordinal);
        _isApplyingAnimationSnapshot = true;
        try
        {
            foreach (ShaderParameterViewModel parameter in GeneratedShaderParameters)
            {
                string key = parameter.ShaderId + "/" + parameter.Definition.DisplayName;
                parameter.Value = _originalShaderUniformValues.TryGetValue(key, out double value)
                    ? value
                    : parameter.Definition.DefaultValue;
            }
        }
        finally
        {
            _isApplyingAnimationSnapshot = false;
        }
        ApplyTopBarAnimation(
            _originalAnimationPattern,
            _originalRibbonCount,
            _originalEdgeGlowStrength,
            _originalAnimationSpeed,
            _originalWaveAmplitude,
            _originalWaveFrequency,
            _originalWaveDetail,
            _originalRibbonThickness,
            _originalLayerSpacing,
            _originalShadowStrength,
            _originalEdgeFadeWidth,
            _originalEdgeFadeStrength,
            _originalParallaxStrength,
            _originalParallaxSpeed,
            _originalSheenStrength,
            _originalSheenWidth,
            _originalSheenSpeed,
            _originalSheenFrequency,
            _originalEtherealSpeed,
            _originalEtherealFlowSpeed,
            _originalEtherealBrightness,
            _originalEtherealIterations,
            _originalEtherealStepBase,
            _originalEtherealStepGrowth,
            _originalEtherealDetailStrength,
            _originalEtherealVerticalSquash,
            _originalEtherealFalloff,
            _originalEtherealBandHeight,
            _originalEtherealBandSoftness,
            _originalEtherealLightCenterX,
            _originalEtherealTintRed,
            _originalEtherealTintGreen,
            _originalEtherealTintBlue,
            _originalFlippingGlassOrbCount,
            _originalFlippingGlassZoom,
            _originalFlippingGlassAnimationSpeed,
            _originalFlippingGlassShearStrength,
            _originalFlippingGlassWarpIndexDivisor,
            _originalFlippingGlassWarpStrength,
            _originalFlippingGlassWarpXFrequency,
            _originalFlippingGlassWarpYFrequency,
            _originalFlippingGlassWarpTimeDivisor,
            _originalFlippingGlassOrbScale,
            _originalFlippingGlassOrbDepth,
            _originalFlippingGlassPathMultiplier,
            _originalFlippingGlassPathFrequency,
            _originalFlippingGlassPathYFrequency,
            _originalFlippingGlassFieldFrequency,
            _originalFlippingGlassPathTimeDivisor,
            _originalFlippingGlassColorPhase,
            _originalFlippingGlassColorCycle,
            _originalFlippingGlassColorSpread,
            _originalFlippingGlassColorAxisRed,
            _originalFlippingGlassColorAxisGreen,
            _originalFlippingGlassColorAxisBlue,
            _originalFlippingGlassBrightness,
            _originalFlippingGlassGamma,
            _originalFlippingGlassRotation,
            _originalFlowCanvasSpeed,
            _originalFlowCanvasRaySteps,
            _originalFlowCanvasTurbulenceSteps,
            _originalFlowCanvasTurbulenceStrength,
            _originalFlowCanvasBrightness,
            _originalFlowCanvasBandHeight,
            _originalFlowCanvasBandSoftness,
            _originalFlowCanvasHorizontalDetail);
    }

    private void ApplyTopBarAnimation(
        TopBarAnimationPattern pattern,
        int ribbonCount,
        double edgeGlowStrength,
        double animationSpeed,
        double waveAmplitude,
        double waveFrequency,
        double waveDetail,
        double ribbonThickness,
        double layerSpacing,
        double shadowStrength,
        double edgeFadeWidth,
        double edgeFadeStrength,
        double parallaxStrength,
        double parallaxSpeed,
        double sheenStrength,
        double sheenWidth,
        double sheenSpeed,
        double sheenFrequency,
        double etherealSpeed,
        double etherealFlowSpeed,
        double etherealBrightness,
        double etherealIterations,
        double etherealStepBase,
        double etherealStepGrowth,
        double etherealDetailStrength,
        double etherealVerticalSquash,
        double etherealFalloff,
        double etherealBandHeight,
        double etherealBandSoftness,
        double etherealLightCenterX,
        double etherealTintRed,
        double etherealTintGreen,
        double etherealTintBlue,
        int flippingGlassOrbCount,
        double flippingGlassZoom,
        double flippingGlassAnimationSpeed,
        double flippingGlassShearStrength,
        double flippingGlassWarpIndexDivisor,
        double flippingGlassWarpStrength,
        double flippingGlassWarpXFrequency,
        double flippingGlassWarpYFrequency,
        double flippingGlassWarpTimeDivisor,
        double flippingGlassOrbScale,
        double flippingGlassOrbDepth,
        double flippingGlassPathMultiplier,
        double flippingGlassPathFrequency,
        double flippingGlassPathYFrequency,
        double flippingGlassFieldFrequency,
        double flippingGlassPathTimeDivisor,
        double flippingGlassColorPhase,
        double flippingGlassColorCycle,
        double flippingGlassColorSpread,
        double flippingGlassColorAxisRed,
        double flippingGlassColorAxisGreen,
        double flippingGlassColorAxisBlue,
        double flippingGlassBrightness,
        double flippingGlassGamma,
        double flippingGlassRotation,
        double flowCanvasSpeed,
        int flowCanvasRaySteps,
        int flowCanvasTurbulenceSteps,
        double flowCanvasTurbulenceStrength,
        double flowCanvasBrightness,
        double flowCanvasBandHeight,
        double flowCanvasBandSoftness,
        double flowCanvasHorizontalDetail)
    {
        _isApplyingAnimationSnapshot = true;
        try
        {
            SelectedAnimationPattern = AnimationPatternOptions.FirstOrDefault(t => t.Pattern == pattern)
                                       ?? AnimationPatternOptions[0];
            RibbonCount = ribbonCount;
            EdgeGlowStrength = edgeGlowStrength;
            AnimationSpeed = animationSpeed;
            WaveAmplitude = waveAmplitude;
            WaveFrequency = waveFrequency;
            WaveDetail = waveDetail;
            RibbonThickness = ribbonThickness;
            LayerSpacing = layerSpacing;
            ShadowStrength = shadowStrength;
            EdgeFadeWidth = edgeFadeWidth;
            EdgeFadeStrength = edgeFadeStrength;
            ParallaxStrength = parallaxStrength;
            ParallaxSpeed = parallaxSpeed;
            SheenStrength = sheenStrength;
            SheenWidth = sheenWidth;
            SheenSpeed = sheenSpeed;
            SheenFrequency = sheenFrequency;
            EtherealSpeed = etherealSpeed;
            EtherealFlowSpeed = etherealFlowSpeed;
            EtherealBrightness = etherealBrightness;
            EtherealIterations = etherealIterations;
            EtherealStepBase = etherealStepBase;
            EtherealStepGrowth = etherealStepGrowth;
            EtherealDetailStrength = etherealDetailStrength;
            EtherealVerticalSquash = etherealVerticalSquash;
            EtherealFalloff = etherealFalloff;
            EtherealBandHeight = etherealBandHeight;
            EtherealBandSoftness = etherealBandSoftness;
            EtherealLightCenterX = etherealLightCenterX;
            EtherealTintRed = etherealTintRed;
            EtherealTintGreen = etherealTintGreen;
            EtherealTintBlue = etherealTintBlue;
            FlippingGlassOrbCount = flippingGlassOrbCount;
            FlippingGlassZoom = flippingGlassZoom;
            FlippingGlassAnimationSpeed = flippingGlassAnimationSpeed;
            FlippingGlassShearStrength = flippingGlassShearStrength;
            FlippingGlassWarpIndexDivisor = flippingGlassWarpIndexDivisor;
            FlippingGlassWarpStrength = flippingGlassWarpStrength;
            FlippingGlassWarpXFrequency = flippingGlassWarpXFrequency;
            FlippingGlassWarpYFrequency = flippingGlassWarpYFrequency;
            FlippingGlassWarpTimeDivisor = flippingGlassWarpTimeDivisor;
            FlippingGlassOrbScale = flippingGlassOrbScale;
            FlippingGlassOrbDepth = flippingGlassOrbDepth;
            FlippingGlassPathMultiplier = flippingGlassPathMultiplier;
            FlippingGlassPathFrequency = flippingGlassPathFrequency;
            FlippingGlassPathYFrequency = flippingGlassPathYFrequency;
            FlippingGlassFieldFrequency = flippingGlassFieldFrequency;
            FlippingGlassPathTimeDivisor = flippingGlassPathTimeDivisor;
            FlippingGlassColorPhase = flippingGlassColorPhase;
            FlippingGlassColorCycle = flippingGlassColorCycle;
            FlippingGlassColorSpread = flippingGlassColorSpread;
            FlippingGlassColorAxisRed = flippingGlassColorAxisRed;
            FlippingGlassColorAxisGreen = flippingGlassColorAxisGreen;
            FlippingGlassColorAxisBlue = flippingGlassColorAxisBlue;
            FlippingGlassBrightness = flippingGlassBrightness;
            FlippingGlassGamma = flippingGlassGamma;
            FlippingGlassRotation = flippingGlassRotation;
            FlowCanvasSpeed = flowCanvasSpeed;
            FlowCanvasRaySteps = flowCanvasRaySteps;
            FlowCanvasTurbulenceSteps = flowCanvasTurbulenceSteps;
            FlowCanvasTurbulenceStrength = flowCanvasTurbulenceStrength;
            FlowCanvasBrightness = flowCanvasBrightness;
            FlowCanvasBandHeight = flowCanvasBandHeight;
            FlowCanvasBandSoftness = flowCanvasBandSoftness;
            FlowCanvasHorizontalDetail = flowCanvasHorizontalDetail;
        }
        finally
        {
            _isApplyingAnimationSnapshot = false;
        }

        this.RaisePropertyChanged(nameof(IsRibbonPatternSelected));
        this.RaisePropertyChanged(nameof(IsLegacyRibbonPatternSelected));
        this.RaisePropertyChanged(nameof(IsEtherealPatternSelected));
        this.RaisePropertyChanged(nameof(IsLegacyEtherealPatternSelected));
        this.RaisePropertyChanged(nameof(IsFlippingGlassPatternSelected));
        this.RaisePropertyChanged(nameof(IsLegacyFlippingGlassPatternSelected));
        this.RaisePropertyChanged(nameof(IsFlagellumVoidPatternSelected));
        this.RaisePropertyChanged(nameof(IsGeneratedShaderPatternSelected));
        this.RaisePropertyChanged(nameof(IsNoAnimationPatternSelected));
        LoadGeneratedShaderParameters(_userSettings.TopBarAnimation);
        SubscribeGeneratedShaderParameterChanges();
        ApplyTopBarAnimation();
    }

    private static bool HasChanged(double current, double original) => Math.Abs(current - original) > 0.0001;

    private bool HasGeneratedShaderChanges()
    {
        IReadOnlyDictionary<string, double> current = _userSettings.TopBarAnimation.ShaderUniformValues;
        if (current.Count != _originalShaderUniformValues.Count) return true;
        foreach (KeyValuePair<string, double> pair in current)
        {
            if (!_originalShaderUniformValues.TryGetValue(pair.Key, out double original) ||
                HasChanged(pair.Value, original)) return true;
        }
        return false;
    }

    private ShaderDefinition? GetSelectedShaderDefinition() => SelectedAnimationPattern is null
        ? null
        : GeneratedShaderCatalog.GetDefinition(SelectedAnimationPattern.Pattern);

    private void LoadGeneratedShaderParameters(TopBarAnimationSettings settings)
    {
        GeneratedShaderParameters.Clear();
        GeneratedShaderParameterGroups.Clear();
        ShaderDefinition? definition = GetSelectedShaderDefinition();
        if (definition is null) return;
        foreach (ShaderUniformDefinition uniform in definition.Uniforms)
        {
            GeneratedShaderParameters.Add(new ShaderParameterViewModel(
                definition.Id,
                uniform,
                settings.GetShaderUniformValue(definition.Id, uniform)));
        }
        foreach (IGrouping<string, ShaderParameterViewModel> group in
                 GeneratedShaderParameters.GroupBy(parameter => parameter.Definition.Group, StringComparer.Ordinal))
            GeneratedShaderParameterGroups.Add(new ShaderParameterGroupViewModel(group.Key, group.ToArray()));
    }

    private void SubscribeGeneratedShaderParameterChanges()
    {
        _generatedShaderSubscriptions.Dispose();
        _generatedShaderSubscriptions = new CompositeDisposable();
        foreach (ShaderParameterViewModel parameter in GeneratedShaderParameters)
        {
            IDisposable subscription = parameter.WhenAnyValue(x => x.Value)
                .Skip(1)
                .Subscribe(value =>
                {
                    if (_isApplyingAnimationSnapshot) return;
                    double normalized = double.IsFinite(value)
                        ? Math.Clamp(value, parameter.Minimum, parameter.Maximum)
                        : parameter.Definition.DefaultValue;
                    if (HasChanged(value, normalized))
                    {
                        parameter.Value = normalized;
                        return;
                    }
                    ApplyTopBarAnimation();
                    UpdateHasChanges();
                });
            _generatedShaderSubscriptions.Add(subscription);
        }
    }
}
