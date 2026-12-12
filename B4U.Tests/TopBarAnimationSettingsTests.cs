using System.Text.Json;
using B4U.Configuration;
using B4U.Generated.Shaders;

namespace B4U.Tests;

public sealed class TopBarAnimationSettingsTests
{
    [Theory]
    [InlineData(TopBarAnimationPattern.FlippingGlass)]
    [InlineData(TopBarAnimationPattern.Vanity)]
    [InlineData(TopBarAnimationPattern.FlowCanvas)]
    public void RemovedPattern_MigratesToRibbonAndDropsOnlyRetiredUniforms(TopBarAnimationPattern pattern)
    {
        var settings = new TopBarAnimationSettings
        {
            Pattern = pattern,
            ShaderUniformValues = new()
            {
                ["flipping-glass/u_time_scale"] = 1,
                ["vanity/u_time_scale"] = 2,
                ["bg-ribbon/u_speed"] = 3
            }
        };

        settings.MigrateRemovedPatterns();

        Assert.Equal(TopBarAnimationPattern.Ribbon, settings.Pattern);
        Assert.Equal("bg-ribbon/u_speed", Assert.Single(settings.ShaderUniformValues).Key);
    }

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
