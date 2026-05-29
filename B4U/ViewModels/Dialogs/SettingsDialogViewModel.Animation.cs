using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using B4U.Configuration;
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

    /// <summary>
    /// Available top-bar animation pattern options.
    /// </summary>
    public ObservableCollection<AnimationPatternOption> AnimationPatternOptions { get; } =
    [
        new AnimationPatternOption("None", TopBarAnimationPattern.None, "No animated top bar background"),
        new AnimationPatternOption("Ribbon", TopBarAnimationPattern.Ribbon, "Layered wave ribbons"),
        new AnimationPatternOption("Ethereal", TopBarAnimationPattern.Ethereal, "Volumetric horizontal light streaks"),
    ];

    /// <summary>
    /// Currently selected top-bar animation pattern.
    /// </summary>
    [Reactive] private AnimationPatternOption? _selectedAnimationPattern;

    /// <summary>
    /// True when the ribbon animation pattern is selected.
    /// </summary>
    public bool IsRibbonPatternSelected => SelectedAnimationPattern?.Pattern == TopBarAnimationPattern.Ribbon;

    /// <summary>
    /// True when the ethereal animation pattern is selected.
    /// </summary>
    public bool IsEtherealPatternSelected => SelectedAnimationPattern?.Pattern == TopBarAnimationPattern.Ethereal;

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
    }

    private void LoadAnimationSettings(TopBarAnimationSettings settings)
    {
        SelectedAnimationPattern = AnimationPatternOptions.FirstOrDefault(t => t.Pattern == settings.Pattern)
                                   ?? AnimationPatternOptions[0];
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
                this.RaisePropertyChanged(nameof(IsEtherealPatternSelected));
                this.RaisePropertyChanged(nameof(IsNoAnimationPatternSelected));
                ApplyTopBarAnimation();
                UpdateHasChanges();
            });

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
                this.WhenAnyValue(x => x.EtherealTintBlue).Select(_ => Unit.Default))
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
               HasChanged(EtherealTintBlue, _originalEtherealTintBlue);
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
    }

    private void CommitOriginalAnimationSettings()
    {
        ApplyTopBarAnimation();
        CaptureOriginalAnimationSettings(_userSettings.TopBarAnimation);
    }

    private void RestoreOriginalAnimationSettings()
    {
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
            _originalEtherealTintBlue);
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
        double etherealTintBlue)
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
        }
        finally
        {
            _isApplyingAnimationSnapshot = false;
        }

        this.RaisePropertyChanged(nameof(IsRibbonPatternSelected));
        this.RaisePropertyChanged(nameof(IsEtherealPatternSelected));
        this.RaisePropertyChanged(nameof(IsNoAnimationPatternSelected));
        ApplyTopBarAnimation();
    }

    private static bool HasChanged(double current, double original) => Math.Abs(current - original) > 0.0001;
}
