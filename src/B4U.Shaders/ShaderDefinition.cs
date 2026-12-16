namespace B4U.Shaders;

/// <summary>Describes one generated production runtime shader.</summary>
public sealed class ShaderDefinition
{
    /// <summary>Initializes a generated shader definition.</summary>
    public ShaderDefinition(
        string id,
        string displayName,
        string source,
        IReadOnlyList<ShaderUniformDefinition> uniforms)
    {
        Id = id;
        DisplayName = displayName;
        Source = source;
        Uniforms = uniforms;
    }

    /// <summary>Stable identifier used by settings and generated code.</summary>
    public string Id { get; }

    /// <summary>User-facing shader name.</summary>
    public string DisplayName { get; }

    /// <summary>Build-generated SkSL source compiled by Skia at runtime.</summary>
    public string Source { get; }

    /// <summary>Editable numeric uniforms declared by the source asset.</summary>
    public IReadOnlyList<ShaderUniformDefinition> Uniforms { get; }
}

/// <summary>Describes one editable component of a shader uniform.</summary>
public sealed class ShaderUniformDefinition
{
    /// <summary>Initializes a shader uniform component definition.</summary>
    public ShaderUniformDefinition(
        string displayName,
        string uniformName,
        int componentIndex,
        int componentCount,
        double defaultValue,
        double minimum,
        double maximum,
        string group,
        string description,
        bool isIntegral)
    {
        DisplayName = displayName;
        UniformName = uniformName;
        ComponentIndex = componentIndex;
        ComponentCount = componentCount;
        DefaultValue = defaultValue;
        Minimum = minimum;
        Maximum = maximum;
        Group = group;
        Description = description;
        IsIntegral = isIntegral;
    }

    /// <summary>Unique settings key, including a vector component suffix when needed.</summary>
    public string DisplayName { get; }

    /// <summary>Name supplied to Skia.</summary>
    public string UniformName { get; }

    /// <summary>Zero-based vector component index.</summary>
    public int ComponentIndex { get; }

    /// <summary>Number of components in the underlying uniform.</summary>
    public int ComponentCount { get; }

    /// <summary>Authored source default.</summary>
    public double DefaultValue { get; }

    /// <summary>Authored minimum.</summary>
    public double Minimum { get; }

    /// <summary>Authored maximum.</summary>
    public double Maximum { get; }

    /// <summary>Authored product UI group.</summary>
    public string Group { get; }

    /// <summary>Authored description.</summary>
    public string Description { get; }

    /// <summary>Whether the shader rounds this value to a whole number.</summary>
    public bool IsIntegral { get; }
}
