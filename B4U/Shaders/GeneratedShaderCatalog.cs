using B4U.Configuration;
using B4U.Generated.Shaders;
using B4U.Shaders;

namespace B4U.Shaders.Runtime;

/// <summary>Maps stable application pattern identifiers to generated production shader definitions.</summary>
public static class GeneratedShaderCatalog
{
    /// <summary>Returns the generated definition for a pattern, or <see langword="null"/> for a legacy pattern.</summary>
    public static ShaderDefinition? GetDefinition(TopBarAnimationPattern pattern) => pattern switch
    {
        TopBarAnimationPattern.Ribbon => BgRibbonShader.Definition,
        TopBarAnimationPattern.Ethereal => EtherealShader.Definition,
        TopBarAnimationPattern.FlippingGlass => FlippingGlassShader.Definition,
        TopBarAnimationPattern.FlagellumVoid => FlagellumVoidShader.Definition,
        TopBarAnimationPattern.GroovySeizure => GroovySeizureShader.Definition,
        TopBarAnimationPattern.Vanity => VanityShader.Definition,
        _ => null
    };
}
