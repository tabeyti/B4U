using B4U.ShaderWorkbench;
using Avalonia.Headless.XUnit;
using SkiaSharp;
using System.Text.Json;
using B4U.Generated.Shaders;
using B4U.Configuration;
using B4U.Shaders.Runtime;
using B4U.ViewModels.Dialogs;

namespace B4U.Tests;

public sealed class ShaderSourceAdapterTests
{
    [Fact]
    public void FlagellumVoidGeneratedDefinitionCompilesAndCarriesAuthoredMetadata()
    {
        B4U.Shaders.ShaderDefinition definition = FlagellumVoidShader.Definition;

        using SKRuntimeEffect? effect = SKRuntimeEffect.CreateShader(definition.Source, out string? errors);

        Assert.NotNull(effect);
        Assert.True(string.IsNullOrWhiteSpace(errors), errors);
        Assert.Equal("flagellum-void", definition.Id);
        Assert.Equal(24, definition.Uniforms.Count);
        Assert.All(definition.Uniforms, uniform => Assert.True(uniform.Minimum < uniform.Maximum));
        Assert.Contains(definition.Uniforms, uniform => uniform.UniformName == "u_sheet_count" && uniform.IsIntegral);
        Assert.Contains(definition.Uniforms, uniform => uniform.UniformName == "u_camera_yaw" && uniform.Group == "Camera");
        Assert.Contains(definition.Uniforms, uniform => uniform.UniformName == "u_orb_hot_core" && uniform.Group == "Plasma Ring");
    }

    [Fact]
    public void EveryPromotedGeneratedDefinitionCompiles()
    {
        B4U.Shaders.ShaderDefinition[] definitions =
        [
            BgRibbonShader.Definition,
            EtherealShader.Definition,
            FlagellumVoidShader.Definition,
            FlippingGlassShader.Definition,
            GroovySeizureShader.Definition,
            VanityShader.Definition
        ];

        Assert.Equal(6, definitions.Select(definition => definition.Id).Distinct().Count());
        foreach (B4U.Shaders.ShaderDefinition definition in definitions)
        {
            using SKRuntimeEffect? effect = SKRuntimeEffect.CreateShader(definition.Source, out string? errors);
            Assert.True(effect is not null, $"{definition.Id}: {errors}");
            Assert.NotEmpty(definition.Uniforms);
            Assert.All(definition.Uniforms, uniform => Assert.True(uniform.Minimum < uniform.Maximum));
        }
    }

    [Fact]
    public void ProductionCatalogMapsGeneratedPatternsAndLeavesLegacyFlowCanvasUnmapped()
    {
        TopBarAnimationPattern[] generatedPatterns =
        [
            TopBarAnimationPattern.Ribbon,
            TopBarAnimationPattern.Ethereal,
            TopBarAnimationPattern.FlippingGlass,
            TopBarAnimationPattern.FlagellumVoid,
            TopBarAnimationPattern.GroovySeizure,
            TopBarAnimationPattern.Vanity
        ];

        Assert.All(generatedPatterns, pattern => Assert.NotNull(GeneratedShaderCatalog.GetDefinition(pattern)));
        Assert.Null(GeneratedShaderCatalog.GetDefinition(TopBarAnimationPattern.FlowCanvas));
        Assert.Null(GeneratedShaderCatalog.GetDefinition(TopBarAnimationPattern.None));
    }

    [Fact]
    public void ToSkSlPreservesShaderAliasesAndMainImageDefinition()
    {
        const string source = """
            #ifdef GL_ES
            precision mediump float;
            #endif
            #define iTime u_time
            void mainImage(out vec4 color, in vec2 fragCoord);
            void main() { vec4 color; mainImage(color, gl_FragCoord.xy); gl_FragColor = color; }
            void mainImage(out vec4 color, in vec2 fragCoord) { color = vec4(iTime + fragCoord.x); }
            """;

        string adapted = ShaderSourceAdapter.ToSkSl(source);

        Assert.Contains("(u_time)", adapted, StringComparison.Ordinal);
        Assert.DoesNotContain("#define", adapted, StringComparison.Ordinal);
        Assert.Contains("void mainImage(out vec4 color, in vec2 fragCoord) {", adapted, StringComparison.Ordinal);
        Assert.DoesNotContain("gl_FragColor", adapted, StringComparison.Ordinal);
        Assert.Contains("vec4 main(vec2 fragCoord)", adapted, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryRepositoryShaderAdaptsAndCompilesAsRuntimeEffect()
    {
        string repositoryRoot = FindRepositoryRoot();
        string[] paths = Directory.GetFiles(Path.Combine(repositoryRoot, "shaders"), "*.glsl")
            .Where(path => !File.ReadAllText(path).Contains("sampler2D", StringComparison.Ordinal))
            .Where(path => !Path.GetFileName(path).Equals("spirit-bomb.glsl", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        List<string> failures = [];

        foreach (string path in paths)
        {
            using SKRuntimeEffect? effect = SKRuntimeEffect.CreateShader(
                ShaderSourceAdapter.ToSkSl(File.ReadAllText(path)),
                out string? errors);
            if (effect is null) failures.Add($"{Path.GetFileName(path)}: {errors}");
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void DiscoverScalarUniformsExpandsSuggestedVectorComponents()
    {
        IReadOnlyList<ShaderUniformViewModel> uniforms = ShaderSourceAdapter.DiscoverScalarUniforms(
            "uniform vec3 u_eth_color_tint; // rgb weighting, ~vec3(1.5, 0.5, 3.0)");

        Assert.Collection(
            uniforms,
            value => { Assert.Equal("u_eth_color_tint.x", value.Name); Assert.Equal(1.5, value.Value); },
            value => { Assert.Equal("u_eth_color_tint.y", value.Name); Assert.Equal(0.5, value.Value); },
            value => { Assert.Equal("u_eth_color_tint.z", value.Name); Assert.Equal(3.0, value.Value); });
    }

    [Fact]
    public void WorkbenchUniform_ClampsDirectInputAndResetsToSourceDefault()
    {
        ShaderUniformViewModel uniform = new("u_speed", 0.4, 0.0, 2.0);

        uniform.Value = 8.0;
        Assert.Equal(2.0, uniform.Value);

        uniform.ResetCommand.Execute(null);
        Assert.Equal(0.4, uniform.Value);
    }

    [Fact]
    public void ProductionShaderParameter_ResetRestoresAuthoredDefault()
    {
        B4U.Shaders.ShaderUniformDefinition definition = Assert.Single(
            FlagellumVoidShader.Definition.Uniforms,
            uniform => uniform.UniformName == "u_sheet_count");
        ShaderParameterViewModel parameter = new(FlagellumVoidShader.Definition.Id, definition, definition.Maximum);

        ((System.Windows.Input.ICommand)parameter.ResetCommand).Execute(null);

        Assert.Equal(definition.DefaultValue, parameter.Value);
    }

    [Fact]
    public void DiscoverScalarUniformsUsesExplicitMetadataInsteadOfNumbersInDescription()
    {
        ShaderUniformViewModel uniform = Assert.Single(ShaderSourceAdapter.DiscoverScalarUniforms(
            "uniform float u_center; // horizontal center, 0=left, 1=right; default(0.5); range(0.0, 1.0)"));

        Assert.Equal(0.5, uniform.DefaultValue);
        Assert.Equal(0.0, uniform.Minimum);
        Assert.Equal(1.0, uniform.Maximum);
        Assert.True(uniform.HasExplicitRange);
        Assert.Contains("(source)", uniform.Definition, StringComparison.Ordinal);
    }

    [Fact]
    public void DiscoverScalarUniformsParsesGroupAndRemovesItFromDescription()
    {
        ShaderUniformViewModel uniform = Assert.Single(ShaderSourceAdapter.DiscoverScalarUniforms(
            "uniform float u_camera_yaw; // default(0.0); range(-1.0, 1.0); group(Camera); horizontal orbit"));

        Assert.Equal("Camera", uniform.Group);
        B4U.Shaders.ParsedShaderUniform parsed = Assert.Single(B4U.Shaders.ShaderSourceAdapter.DiscoverUniforms(
            "uniform float u_camera_yaw; // default(0.0); range(-1.0, 1.0); group(Camera); horizontal orbit"));
        Assert.Equal("horizontal orbit", parsed.Description);
    }

    [Fact]
    public void DiscoverScalarUniformsDefaultsMissingOrBlankGroupToGeneral()
    {
        IReadOnlyList<B4U.Shaders.ParsedShaderUniform> uniforms = B4U.Shaders.ShaderSourceAdapter.DiscoverUniforms("""
            uniform float u_first; // default(1.0); range(0.0, 2.0); no group
            uniform float u_second; // default(1.0); range(0.0, 2.0); group( ); blank group
            """);

        Assert.All(uniforms, uniform => Assert.Equal(B4U.Shaders.ShaderSourceAdapter.DefaultUniformGroup, uniform.Group));
    }

    [Fact]
    public void ThemeLuminanceUniformIsEngineManaged()
    {
        Assert.Empty(ShaderSourceAdapter.DiscoverScalarUniforms(
            "uniform float u_b4u_theme_luminance;"));
    }

    [Fact]
    public void DiscoverScalarUniformsLabelsFallbackBoundsAsInferred()
    {
        ShaderUniformViewModel uniform = Assert.Single(ShaderSourceAdapter.DiscoverScalarUniforms(
            "uniform float u_speed; // default(3.0); no authored range"));

        Assert.Equal(0.0, uniform.Minimum);
        Assert.Equal(12.0, uniform.Maximum);
        Assert.False(uniform.HasExplicitRange);
        Assert.Contains("(inferred)", uniform.Definition, StringComparison.Ordinal);
    }

    [Fact]
    public void DiscoverScalarUniformsDoesNotExposeEngineManagedUniforms()
    {
        IReadOnlyList<ShaderUniformViewModel> uniforms = ShaderSourceAdapter.DiscoverScalarUniforms("""
            uniform vec2 u_resolution;
            uniform float u_time;
            uniform vec3 u_background_color;
            uniform float u_speed; // default(0.4); range(0.0, 2.0)
            """);

        ShaderUniformViewModel speed = Assert.Single(uniforms);
        Assert.Equal("u_speed", speed.Name);
        Assert.Equal(0.4, speed.Value);
    }

    [Fact]
    public void SelectedThemeAppliesThroughThemeService()
    {
        StubThemeService themeService = new();
        MainWindowViewModel viewModel = CreateViewModel(themeService);

        viewModel.SelectedTheme = Assert.Single(viewModel.ThemeOptions, option => option.Theme == WorkbenchTheme.Aquatic);

        Assert.Equal(WorkbenchTheme.Aquatic, themeService.AppliedTheme);
    }

    [Fact]
    public void ResetAllUniforms_RestoresEveryWorkbenchSourceDefault()
    {
        MainWindowViewModel viewModel = CreateViewModel(new StubThemeService());
        Assert.NotEmpty(viewModel.Uniforms);
        foreach (ShaderUniformViewModel uniform in viewModel.Uniforms)
        {
            uniform.Value = uniform.Maximum;
        }

        viewModel.ResetAllUniformsCommand.Execute(null);

        Assert.All(viewModel.Uniforms, uniform => Assert.Equal(uniform.DefaultValue, uniform.Value));
    }

    [Fact]
    public void DiscoverUniformNamesCachesOnlyDeclaredUniforms()
    {
        IReadOnlySet<string> names = ShaderSourceAdapter.DiscoverUniformNames("""
            uniform vec2 u_resolution;
            uniform float u_time;
            vec4 main(vec2 fragCoord) { return vec4(1.0); }
            """);

        Assert.Equal(2, names.Count);
        Assert.Contains("u_resolution", names);
        Assert.Contains("u_time", names);
        Assert.DoesNotContain("u_background_color", names);
    }

    [Fact]
    public void SelectedPreviewModeUpdatesLayoutFlags()
    {
        MainWindowViewModel viewModel = CreateViewModel(new StubThemeService());

        viewModel.SelectedPreviewMode = Assert.Single(viewModel.PreviewModes, option => option.Mode == ShaderPreviewMode.FullCanvas);

        Assert.False(viewModel.IsTopBarPreview);
        Assert.True(viewModel.IsFullCanvasPreview);
    }

    [AvaloniaFact]
    public void ShaderCodeEditorSynchronizesSourceTextIntoDocument()
    {
        ShaderCodeEditor editor = new();
        editor.SourceText = "uniform float u_time;";
        Avalonia.Controls.Window window = new() { Content = editor };
        window.Show();

        Assert.Equal("uniform float u_time;", editor.Editor.Text);
        Assert.Equal("uniform float u_time;", editor.Editor.Document.Text);
        window.Close();
    }

    [Fact]
    public void GroovySeizureExposesLiveTweakUniformsWithDeclaredRanges()
    {
        string shaders = Path.Combine(FindRepositoryRoot(), "shaders");
        IReadOnlyList<ShaderUniformViewModel> groovy = ShaderSourceAdapter.DiscoverScalarUniforms(
            File.ReadAllText(Path.Combine(shaders, "groovy-seizure.glsl")));

        Assert.True(groovy.Count(value => value.Name.StartsWith("u_groovy_", StringComparison.Ordinal)) >= 17);
    }

    [Fact]
    public void ThemeAwareAssetsDeclareProductionPaletteContracts()
    {
        string shaders = Path.Combine(FindRepositoryRoot(), "shaders");
        string ribbon = File.ReadAllText(Path.Combine(shaders, "bg-ribbon.glsl"));
        string groovy = File.ReadAllText(Path.Combine(shaders, "groovy-seizure.glsl"));

        Assert.Contains("uniform vec3 u_palette_4;", ribbon, StringComparison.Ordinal);
        Assert.Contains("return mix(u_background_color, themedColor, 0.72);", ribbon, StringComparison.Ordinal);
        Assert.Contains("uniform vec3 u_background_color;", groovy, StringComparison.Ordinal);
        Assert.Contains("uniform float u_groovy_theme_mix;", groovy, StringComparison.Ordinal);

        IReadOnlyList<ShaderUniformViewModel> ribbonUniforms = ShaderSourceAdapter.DiscoverScalarUniforms(ribbon);
        Assert.Equal(5.0, Assert.Single(ribbonUniforms, value => value.Name == "u_ribbon_count").Value);
        Assert.Equal(0.08, Assert.Single(ribbonUniforms, value => value.Name == "u_animation_speed").Value);
        Assert.Equal(16.0, Assert.Single(ribbonUniforms, value => value.Name == "u_shadow_strength").Value);
        Assert.Equal(1.0, Assert.Single(ribbonUniforms, value => value.Name == "u_sheen_strength").Value);
    }

    [Fact]
    public void WorkbenchCandidateAssetsDeclareExplicitSliderMetadata()
    {
        string shaders = Path.Combine(FindRepositoryRoot(), "shaders");
        string[] candidates =
        [
            "bg-ribbon.glsl",
            "ethereal.glsl",
            "flipping-glass.glsl",
            "groovy-seizure.glsl",
            "flagellum-void.glsl",
            "vanity.glsl"
        ];

        foreach (string candidate in candidates)
        {
            IReadOnlyList<ShaderUniformViewModel> uniforms = ShaderSourceAdapter.DiscoverScalarUniforms(
                File.ReadAllText(Path.Combine(shaders, candidate)));
            Assert.NotEmpty(uniforms);
            Assert.All(uniforms, uniform => Assert.True(uniform.HasExplicitRange, $"{candidate}: {uniform.Name}"));
            Assert.All(uniforms, uniform => Assert.NotEqual(
                B4U.Shaders.ShaderSourceAdapter.DefaultUniformGroup,
                uniform.Group));

            IReadOnlyList<B4U.Shaders.ParsedShaderUniform> parsed = B4U.Shaders.ShaderSourceAdapter.DiscoverUniforms(
                File.ReadAllText(Path.Combine(shaders, candidate)));
            Assert.All(parsed, uniform => Assert.True(uniform.HasExplicitDefault, $"{candidate}: {uniform.DisplayName}"));
        }

        IReadOnlyList<ShaderUniformViewModel> ethereal = ShaderSourceAdapter.DiscoverScalarUniforms(
            File.ReadAllText(Path.Combine(shaders, "ethereal.glsl")));
        ShaderUniformViewModel speed = Assert.Single(ethereal, uniform => uniform.Name == "u_eth_speed");
        Assert.Equal(0.2, speed.DefaultValue);
        Assert.Equal(0.0, speed.Minimum);
        Assert.Equal(1.2, speed.Maximum);
    }

    [Fact]
    public void ShaderPresetExporterWritesVersionedProductionHandoff()
    {
        string directory = Directory.CreateTempSubdirectory("b4u-shader-preset-").FullName;
        try
        {
            string shaderPath = Path.Combine(directory, "candidate.glsl");
            const string source = "uniform float u_speed; // default(0.4); range(0.0, 2.0)";
            File.WriteAllText(shaderPath, source);
            ShaderPresetExporter exporter = new();

            string path = exporter.Export(new ShaderPresetRequest(
                directory,
                "candidate",
                shaderPath,
                source,
                118,
                "Top bar",
                "Aquatic",
                new Dictionary<string, ShaderPresetUniform>
                {
                    ["u_speed"] = new ShaderPresetUniform(0.75, 0.4, 0.0, 2.0, "Motion")
                }));

            using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(3, json.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.Equal("Motion", json.RootElement.GetProperty("uniforms").GetProperty("u_speed").GetProperty("group").GetString());
            Assert.Equal("candidate.glsl", json.RootElement.GetProperty("asset").GetString());
            Assert.True(json.RootElement.GetProperty("sourceMatchesAsset").GetBoolean());
            JsonElement speed = json.RootElement.GetProperty("uniforms").GetProperty("u_speed");
            Assert.Equal(0.75, speed.GetProperty("value").GetDouble());
            Assert.Equal(0.4, speed.GetProperty("default").GetDouble());
            Assert.Equal(0.0, speed.GetProperty("minimum").GetDouble());
            Assert.Equal(2.0, speed.GetProperty("maximum").GetDouble());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ExportPresetPublishesPathAndRevealAction()
    {
        StubPresetExporter exporter = new();
        StubShellService shell = new();
        MainWindowViewModel viewModel = new(new StubThemeService(), exporter, shell);

        viewModel.ExportPreset();
        viewModel.RevealExport();

        Assert.Equal(exporter.Path, viewModel.LastExportPath);
        Assert.True(viewModel.HasExport);
        Assert.Contains(exporter.Path, viewModel.Status, StringComparison.Ordinal);
        Assert.Equal(exporter.Path, shell.RevealedPath);
        Assert.NotNull(exporter.Request);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "B4U.slnx"))) directory = directory.Parent;
        return Assert.IsType<DirectoryInfo>(directory).FullName;
    }

    private static MainWindowViewModel CreateViewModel(IWorkbenchThemeService themeService) =>
        new(themeService, new StubPresetExporter(), new StubShellService());

    private sealed class StubThemeService : IWorkbenchThemeService
    {
        public WorkbenchTheme? AppliedTheme { get; private set; }
        public void Apply(WorkbenchTheme theme) => AppliedTheme = theme;
    }

    private sealed class StubPresetExporter : IShaderPresetExporter
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "candidate.b4u-preset.json");
        public ShaderPresetRequest? Request { get; private set; }

        public string Export(ShaderPresetRequest request)
        {
            Request = request;
            return Path;
        }
    }

    private sealed class StubShellService : IWorkbenchShellService
    {
        public string? RevealedPath { get; private set; }
        public void RevealFile(string path) => RevealedPath = path;
    }
}
