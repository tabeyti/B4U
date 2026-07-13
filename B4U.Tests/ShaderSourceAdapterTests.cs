using B4U.ShaderWorkbench;
using Avalonia.Headless.XUnit;
using SkiaSharp;

namespace B4U.Tests;

public sealed class ShaderSourceAdapterTests
{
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
        string[] paths = Directory.GetFiles(Path.Combine(repositoryRoot, "B4U", "Assets"), "*.glsl")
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
    public void DiscoverScalarUniformsDoesNotExposeEngineManagedUniforms()
    {
        IReadOnlyList<ShaderUniformViewModel> uniforms = ShaderSourceAdapter.DiscoverScalarUniforms("""
            uniform vec2 u_resolution;
            uniform float u_time;
            uniform vec3 u_background_color;
            uniform float u_speed; // 0.4
            """);

        ShaderUniformViewModel speed = Assert.Single(uniforms);
        Assert.Equal("u_speed", speed.Name);
        Assert.Equal(0.4, speed.Value);
    }

    [Fact]
    public void SelectedThemeAppliesThroughThemeService()
    {
        StubThemeService themeService = new();
        MainWindowViewModel viewModel = new(themeService);

        viewModel.SelectedTheme = Assert.Single(viewModel.ThemeOptions, option => option.Theme == WorkbenchTheme.Aquatic);

        Assert.Equal(WorkbenchTheme.Aquatic, themeService.AppliedTheme);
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
        MainWindowViewModel viewModel = new(new StubThemeService());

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
    public void RadVortexAndGroovyExposeLiveTweakUniformsWithDeclaredRanges()
    {
        string assets = Path.Combine(FindRepositoryRoot(), "B4U", "Assets");
        IReadOnlyList<ShaderUniformViewModel> rad = ShaderSourceAdapter.DiscoverScalarUniforms(File.ReadAllText(Path.Combine(assets, "rad_vortex.glsl")));
        IReadOnlyList<ShaderUniformViewModel> groovy = ShaderSourceAdapter.DiscoverScalarUniforms(File.ReadAllText(Path.Combine(assets, "groovy_seizure.glsl")));

        Assert.True(rad.Count(value => value.Name.StartsWith("u_rad_", StringComparison.Ordinal)) >= 19);
        Assert.True(groovy.Count(value => value.Name.StartsWith("u_groovy_", StringComparison.Ordinal)) >= 17);
        ShaderUniformViewModel yaw = Assert.Single(rad, value => value.Name == "u_rad_yaw");
        Assert.Equal(-1.0, yaw.Minimum);
        Assert.Equal(1.0, yaw.Maximum);
    }

    [Fact]
    public void ThemeAwareAssetsDeclareProductionPaletteContracts()
    {
        string assets = Path.Combine(FindRepositoryRoot(), "B4U", "Assets");
        string ribbon = File.ReadAllText(Path.Combine(assets, "bg-ribbon.glsl"));
        string comets = File.ReadAllText(Path.Combine(assets, "comets.glsl"));
        string groovy = File.ReadAllText(Path.Combine(assets, "groovy_seizure.glsl"));

        Assert.Contains("uniform vec3 u_palette_4;", ribbon, StringComparison.Ordinal);
        Assert.Contains("return mix(u_background_color, themedColor, 0.72);", ribbon, StringComparison.Ordinal);
        Assert.Contains("uniform vec3 u_high_color;", comets, StringComparison.Ordinal);
        Assert.Contains("uniform float u_com_theme_mix;", comets, StringComparison.Ordinal);
        Assert.Contains("uniform vec3 u_background_color;", groovy, StringComparison.Ordinal);
        Assert.Contains("uniform float u_groovy_theme_mix;", groovy, StringComparison.Ordinal);

        IReadOnlyList<ShaderUniformViewModel> ribbonUniforms = ShaderSourceAdapter.DiscoverScalarUniforms(ribbon);
        Assert.Equal(5.0, Assert.Single(ribbonUniforms, value => value.Name == "u_ribbon_count").Value);
        Assert.Equal(0.08, Assert.Single(ribbonUniforms, value => value.Name == "u_animation_speed").Value);
        Assert.Equal(16.0, Assert.Single(ribbonUniforms, value => value.Name == "u_shadow_strength").Value);
        Assert.Equal(1.0, Assert.Single(ribbonUniforms, value => value.Name == "u_sheen_strength").Value);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "B4U.slnx"))) directory = directory.Parent;
        return Assert.IsType<DirectoryInfo>(directory).FullName;
    }

    private sealed class StubThemeService : IWorkbenchThemeService
    {
        public WorkbenchTheme? AppliedTheme { get; private set; }
        public void Apply(WorkbenchTheme theme) => AppliedTheme = theme;
    }
}
