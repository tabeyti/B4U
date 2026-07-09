using System;

namespace B4U.Animations;

internal sealed record SplashAnimationSettings
{
    public static SplashAnimationSettings Default { get; } = new();

    public TimeSpan TotalDuration { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan FrameInterval { get; init; } = TimeSpan.FromMilliseconds(16);
    public TimeSpan LogoSpinDuration { get; init; } = TimeSpan.FromSeconds(2);
    public TimeSpan TextBaseDelay { get; init; } = TimeSpan.FromSeconds(1.55);
    public TimeSpan TextStagger { get; init; } = TimeSpan.FromSeconds(0.20);
    public double RootFadeInCue { get; init; } = 0.10;
    public double RootFadeOutCue { get; init; } = 0.90;
    public double LogoEnterEndCue { get; init; } = 0.20;
    public double LogoExitStartCue { get; init; } = 0.87;
    public double LogoCollapseCue { get; init; } = 0.90;
    public double LogoSpinDegrees { get; init; } = 2880;
    public double LogoCollapsedScaleX { get; init; } = 0;
    public double LogoCollapsedScaleY { get; init; } = 700;
    public double LogoExitScaleX { get; init; } = -0.2;
    public double LogoExitScaleY { get; init; } = 900;
    public TimeSpan TextDuration { get; init; } = TimeSpan.FromSeconds(3.45);
    public double TextFadeInCue { get; init; } = 0.25;
    public double TextHoldCue { get; init; } = 0.75;
    public double TextCollapseCue { get; init; } = 0.85;
    public double TextExitScaleX { get; init; } = 0;
    public double TextExitScaleY { get; init; } = 500;
}
