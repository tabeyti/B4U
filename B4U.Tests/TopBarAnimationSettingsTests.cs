using System.Text.Json;
using B4U.Configuration;
using B4U.Controls;
using B4U.Generated.Shaders;

namespace B4U.Tests;

public sealed class TopBarAnimationSettingsTests
{
    [Fact]
    public void GeneratedShaderSettings_CloneAndSerializeWithoutLoss()
    {
        var settings = new TopBarAnimationSettings { Pattern = TopBarAnimationPattern.FlagellumVoid };
        var uniform = Assert.Single(FlagellumVoidShader.Definition.Uniforms,
            value => value.UniformName == "u_sheet_count");
        settings.SetShaderUniformValue(FlagellumVoidShader.Definition.Id, uniform, 11d);

        TopBarAnimationSettings clone = settings.Clone();
        string json = JsonSerializer.Serialize(settings);
        TopBarAnimationSettings restored = JsonSerializer.Deserialize<TopBarAnimationSettings>(json)
            ?? throw new InvalidOperationException("Generated shader settings failed to deserialize.");

        Assert.Equal(11d, clone.GetShaderUniformValue(FlagellumVoidShader.Definition.Id, uniform));
        Assert.Equal(11d, restored.GetShaderUniformValue(FlagellumVoidShader.Definition.Id, uniform));
        Assert.NotSame(settings.ShaderUniformValues, clone.ShaderUniformValues);
    }

    [Fact]
    public void FlowCanvasSettings_CloneAndSerializeWithoutLoss()
    {
        var settings = new TopBarAnimationSettings
        {
            Pattern = TopBarAnimationPattern.FlowCanvas,
            FlowCanvasSpeed = 1.4,
            FlowCanvasRaySteps = 24,
            FlowCanvasTurbulenceSteps = 8,
            FlowCanvasTurbulenceStrength = 1.3,
            FlowCanvasBrightness = 1.2,
            FlowCanvasBandHeight = 0.7,
            FlowCanvasBandSoftness = 0.2,
            FlowCanvasHorizontalDetail = 5.0
        };

        TopBarAnimationSettings clone = settings.Clone();
        string json = JsonSerializer.Serialize(settings);
        TopBarAnimationSettings restored = JsonSerializer.Deserialize<TopBarAnimationSettings>(json)
            ?? throw new InvalidOperationException("Flow Canvas settings failed to deserialize.");

        AssertFlowCanvasSettingsEqual(settings, clone);
        AssertFlowCanvasSettingsEqual(settings, restored);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void FlowCanvasBackground_CompilesRuntimeShader()
    {
        var control = new FlowCanvasBackground();
        Assert.NotNull(control);
    }

    [Fact]
    public void FlippingGlassSettings_CloneAndSerializeWithoutLoss()
    {
        var settings = new TopBarAnimationSettings
        {
            Pattern = TopBarAnimationPattern.FlippingGlass,
            FlippingGlassOrbCount = 27,
            FlippingGlassZoom = 1400.5,
            FlippingGlassAnimationSpeed = 0.75,
            FlippingGlassShearStrength = 0.004,
            FlippingGlassWarpIndexDivisor = 0.3,
            FlippingGlassWarpStrength = 0.42,
            FlippingGlassWarpXFrequency = 12.5,
            FlippingGlassWarpYFrequency = 18.5,
            FlippingGlassWarpTimeDivisor = 42.0,
            FlippingGlassOrbScale = 11.0,
            FlippingGlassOrbDepth = 8.0,
            FlippingGlassPathMultiplier = 4.0,
            FlippingGlassPathFrequency = 31.0,
            FlippingGlassPathYFrequency = 5.0,
            FlippingGlassFieldFrequency = 240.0,
            FlippingGlassPathTimeDivisor = 120.0,
            FlippingGlassColorPhase = 3.0,
            FlippingGlassColorCycle = 7.0,
            FlippingGlassColorSpread = 0.8,
            FlippingGlassColorAxisRed = -2.0,
            FlippingGlassColorAxisGreen = 8.0,
            FlippingGlassColorAxisBlue = 1.0,
            FlippingGlassBrightness = 1.4,
            FlippingGlassGamma = 2.8,
            FlippingGlassRotation = 270.0
        };

        TopBarAnimationSettings clone = settings.Clone();
        string json = JsonSerializer.Serialize(clone);
        TopBarAnimationSettings restored = JsonSerializer.Deserialize<TopBarAnimationSettings>(json)
            ?? throw new InvalidOperationException("Top-bar animation settings did not deserialize.");

        AssertFlippingGlassSettingsEqual(settings, restored);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void FlippingGlassBackground_CompilesRuntimeShader()
    {
        var control = new FlippingGlassBackground();

        Assert.NotNull(control);
    }

    private static void AssertFlippingGlassSettingsEqual(
        TopBarAnimationSettings expected,
        TopBarAnimationSettings actual)
    {
        Assert.Equal(expected.Pattern, actual.Pattern);
        Assert.Equal(expected.FlippingGlassOrbCount, actual.FlippingGlassOrbCount);
        Assert.Equal(expected.FlippingGlassZoom, actual.FlippingGlassZoom);
        Assert.Equal(expected.FlippingGlassAnimationSpeed, actual.FlippingGlassAnimationSpeed);
        Assert.Equal(expected.FlippingGlassShearStrength, actual.FlippingGlassShearStrength);
        Assert.Equal(expected.FlippingGlassWarpIndexDivisor, actual.FlippingGlassWarpIndexDivisor);
        Assert.Equal(expected.FlippingGlassWarpStrength, actual.FlippingGlassWarpStrength);
        Assert.Equal(expected.FlippingGlassWarpXFrequency, actual.FlippingGlassWarpXFrequency);
        Assert.Equal(expected.FlippingGlassWarpYFrequency, actual.FlippingGlassWarpYFrequency);
        Assert.Equal(expected.FlippingGlassWarpTimeDivisor, actual.FlippingGlassWarpTimeDivisor);
        Assert.Equal(expected.FlippingGlassOrbScale, actual.FlippingGlassOrbScale);
        Assert.Equal(expected.FlippingGlassOrbDepth, actual.FlippingGlassOrbDepth);
        Assert.Equal(expected.FlippingGlassPathMultiplier, actual.FlippingGlassPathMultiplier);
        Assert.Equal(expected.FlippingGlassPathFrequency, actual.FlippingGlassPathFrequency);
        Assert.Equal(expected.FlippingGlassPathYFrequency, actual.FlippingGlassPathYFrequency);
        Assert.Equal(expected.FlippingGlassFieldFrequency, actual.FlippingGlassFieldFrequency);
        Assert.Equal(expected.FlippingGlassPathTimeDivisor, actual.FlippingGlassPathTimeDivisor);
        Assert.Equal(expected.FlippingGlassColorPhase, actual.FlippingGlassColorPhase);
        Assert.Equal(expected.FlippingGlassColorCycle, actual.FlippingGlassColorCycle);
        Assert.Equal(expected.FlippingGlassColorSpread, actual.FlippingGlassColorSpread);
        Assert.Equal(expected.FlippingGlassColorAxisRed, actual.FlippingGlassColorAxisRed);
        Assert.Equal(expected.FlippingGlassColorAxisGreen, actual.FlippingGlassColorAxisGreen);
        Assert.Equal(expected.FlippingGlassColorAxisBlue, actual.FlippingGlassColorAxisBlue);
        Assert.Equal(expected.FlippingGlassBrightness, actual.FlippingGlassBrightness);
        Assert.Equal(expected.FlippingGlassGamma, actual.FlippingGlassGamma);
        Assert.Equal(expected.FlippingGlassRotation, actual.FlippingGlassRotation);
    }

    private static void AssertFlowCanvasSettingsEqual(TopBarAnimationSettings expected, TopBarAnimationSettings actual)
    {
        Assert.Equal(expected.Pattern, actual.Pattern);
        Assert.Equal(expected.FlowCanvasSpeed, actual.FlowCanvasSpeed);
        Assert.Equal(expected.FlowCanvasRaySteps, actual.FlowCanvasRaySteps);
        Assert.Equal(expected.FlowCanvasTurbulenceSteps, actual.FlowCanvasTurbulenceSteps);
        Assert.Equal(expected.FlowCanvasTurbulenceStrength, actual.FlowCanvasTurbulenceStrength);
        Assert.Equal(expected.FlowCanvasBrightness, actual.FlowCanvasBrightness);
        Assert.Equal(expected.FlowCanvasBandHeight, actual.FlowCanvasBandHeight);
        Assert.Equal(expected.FlowCanvasBandSoftness, actual.FlowCanvasBandSoftness);
        Assert.Equal(expected.FlowCanvasHorizontalDetail, actual.FlowCanvasHorizontalDetail);
    }
}
