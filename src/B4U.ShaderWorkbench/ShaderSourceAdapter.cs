namespace B4U.ShaderWorkbench;

/// <summary>Workbench facade over the shared production shader adapter.</summary>
public static class ShaderSourceAdapter
{
    /// <summary>Adapts constrained GLSL to Skia runtime-effect SkSL.</summary>
    public static string ToSkSl(string source) => B4U.Shaders.ShaderSourceAdapter.ToSkSl(source);

    /// <summary>Discovers editable scalar components for the workbench uniform rail.</summary>
    public static IReadOnlyList<ShaderUniformViewModel> DiscoverScalarUniforms(string source)
    {
        IReadOnlyList<B4U.Shaders.ParsedShaderUniform> parsed = B4U.Shaders.ShaderSourceAdapter.DiscoverUniforms(source);
        List<ShaderUniformViewModel> uniforms = new(parsed.Count);
        foreach (B4U.Shaders.ParsedShaderUniform uniform in parsed)
        {
            uniforms.Add(new ShaderUniformViewModel(
                uniform.DisplayName,
                uniform.DefaultValue,
                uniform.Minimum,
                uniform.Maximum,
                uniform.UniformName,
                uniform.ComponentIndex,
                uniform.ComponentCount,
                uniform.HasExplicitRange,
                uniform.Group));
        }
        return uniforms;
    }

    /// <summary>Returns the declared uniform names in adapted source.</summary>
    public static IReadOnlySet<string> DiscoverUniformNames(string source) =>
        new HashSet<string>(B4U.Shaders.ShaderSourceAdapter.DiscoverUniformNames(source), StringComparer.Ordinal);
}
