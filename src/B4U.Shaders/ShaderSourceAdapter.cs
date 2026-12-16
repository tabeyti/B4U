using System.Globalization;
using System.Text.RegularExpressions;

namespace B4U.Shaders;

/// <summary>Adapts B4U's constrained Shadertoy-style GLSL into Skia runtime-effect SkSL.</summary>
public static class ShaderSourceAdapter
{
    private static readonly Regex PreprocessorLine = new(@"(?m)^\s*#(?:ifn?def|if|else|endif|version|extension)\b.*$", RegexOptions.Compiled);
    private static readonly Regex PrecisionLine = new(@"(?m)^\s*precision\s+\w+\s+\w+\s*;\s*$", RegexOptions.Compiled);
    private static readonly Regex MainWrapper = new(@"(?s)void\s+main\s*\(\s*\)\s*\{.*?gl_FragColor\s*=.*?;\s*\}", RegexOptions.Compiled);
    private static readonly Regex MainImageDeclaration = new(@"(?m)^\s*void\s+mainImage\s*\([^;\r\n]+;\s*$", RegexOptions.Compiled);
    private static readonly Regex ObjectMacro = new(@"(?m)^\s*#define\s+(\w+)\s+([^\r\n]+)\r?$", RegexOptions.Compiled);
    private static readonly Regex DirectMainSignature = new(@"\bvoid\s+main\s*\(\s*\)", RegexOptions.Compiled);
    private static readonly Regex FragmentColorAssignment = new(@"gl_FragColor\s*=\s*(.*?);", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex FwidthCall = new(@"\bfwidth\s*\([^()]+\)", RegexOptions.Compiled);
    private static readonly Regex BackgroundColorConstant = new(@"(?m)^\s*const\s+vec3\s+BACKGROUND_COLOR\s*=\s*[^;]+;[^\r\n]*$", RegexOptions.Compiled);
    private static readonly Regex PaletteFunction = new(@"(?s)vec3\s+paletteColor\s*\(\s*float\s+index\s*\)\s*\{.*?\r?\n\}", RegexOptions.Compiled);
    private static readonly Regex NumericUniform = new(@"(?m)^\s*uniform\s+(float|vec[234])\s+(\w+)\s*;\s*(?://\s*(.*))?$", RegexOptions.Compiled);
    private static readonly Regex DefaultVector = new(@"default\s*\(\s*vec[234]\s*\(([^)]+)\)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex LegacySuggestedVector = new(@"~\s*vec[234]\s*\(([^)]+)\)", RegexOptions.Compiled);
    private static readonly Regex DefaultScalar = new(@"default\s*\(\s*([-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex LegacySuggestedScalar = new(@"~\s*([-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?)", RegexOptions.Compiled);
    private static readonly Regex UniformDeclaration = new(@"(?m)^\s*uniform\s+\w+\s+(\w+)\s*;", RegexOptions.Compiled);
    private static readonly Regex Number = new(@"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?", RegexOptions.Compiled);
    private static readonly Regex SuggestedRange = new(@"range\(\s*([-+]?(?:\d+\.?\d*|\.\d+))\s*,\s*([-+]?(?:\d+\.?\d*|\.\d+))\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex GroupToken = new(@"group\s*\(\s*([^)]+?)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex MetadataToken = new(@"(?:default|range|group)\s*\([^;]+\)\s*;?", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Group assigned when a uniform does not author group metadata.</summary>
    public const string DefaultUniformGroup = "General";

    /// <summary>Converts supported GLSL source to SkSL.</summary>
    public static string ToSkSl(string source)
    {
        string result = PreprocessorLine.Replace(source, string.Empty);
        result = PrecisionLine.Replace(result, string.Empty);
        result = ExpandObjectMacros(result);
        result = InjectThemeBindings(result);
        bool hasMainImage = result.IndexOf("void mainImage", StringComparison.Ordinal) >= 0;
        if (hasMainImage) result = MainWrapper.Replace(result, string.Empty);
        result = result.Replace("texture2D(", "texture(");
        result = FwidthCall.Replace(result, "(1.0 / min(u_resolution.x, u_resolution.y))");
        if (hasMainImage)
        {
            result = MainImageDeclaration.Replace(result, string.Empty);
            result += "\nvec4 main(vec2 fragCoord) { vec4 color; mainImage(color, fragCoord); return color; }\n";
        }
        else
        {
            result = DirectMainSignature.Replace(result, "vec4 main(vec2 skFragCoord)", 1);
            result = result.Replace("gl_FragCoord.xy", "skFragCoord");
            result = result.Replace("gl_FragCoord", "vec4(skFragCoord, 0.0, 1.0)");
            result = FragmentColorAssignment.Replace(result, "return $1;");
        }

        return result;
    }

    /// <summary>Discovers editable numeric uniform components and their authored metadata.</summary>
    public static IReadOnlyList<ParsedShaderUniform> DiscoverUniforms(string source)
    {
        List<ParsedShaderUniform> uniforms = new();
        foreach (Match match in NumericUniform.Matches(source))
        {
            string type = match.Groups[1].Value;
            string name = match.Groups[2].Value;
            if (IsEngineManagedUniform(name)) continue;
            int componentCount = type == "float" ? 1 : type[type.Length - 1] - '0';
            string comment = match.Groups[3].Value;
            double[] initialValues = ParseSuggestedValues(comment, componentCount, name, out bool hasDefault);
            (double? suggestedMinimum, double? suggestedMaximum) = ParseSuggestedRange(comment);
            bool hasExplicitRange = suggestedMinimum.HasValue && suggestedMaximum.HasValue;
            string group = ParseGroup(comment);
            string description = MetadataToken.Replace(comment, string.Empty).Trim(' ', ';');
            bool isIntegral = description.IndexOf("rounded", StringComparison.OrdinalIgnoreCase) >= 0
                || description.IndexOf("whole number", StringComparison.OrdinalIgnoreCase) >= 0;
            for (int componentIndex = 0; componentIndex < componentCount; componentIndex++)
            {
                double initial = initialValues[componentIndex];
                double maximum = suggestedMaximum ?? Math.Max(2d, Math.Abs(initial) * 4d);
                double minimum = suggestedMinimum ?? (initial < 0 ? -maximum : 0d);
                if (minimum >= maximum)
                {
                    maximum = Math.Max(2d, Math.Abs(initial) * 4d);
                    minimum = initial < 0 ? -maximum : 0d;
                    hasExplicitRange = false;
                }
                initial = Math.Max(minimum, Math.Min(maximum, initial));
                string displayName = componentCount == 1 ? name : name + "." + "xyzw"[componentIndex];
                uniforms.Add(new ParsedShaderUniform(displayName, initial, minimum, maximum, name,
                    componentIndex, componentCount, hasDefault, hasExplicitRange, group, description, isIntegral));
            }
        }

        return uniforms;
    }

    /// <summary>Returns every declared uniform name in adapted source.</summary>
    public static IReadOnlyCollection<string> DiscoverUniformNames(string source)
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (Match match in UniformDeclaration.Matches(source)) names.Add(match.Groups[1].Value);
        return names;
    }

    private static string InjectThemeBindings(string source)
    {
        string result = BackgroundColorConstant.Replace(source, "uniform vec3 u_b4u_background_color;");
        result = Regex.Replace(result, @"\bBACKGROUND_COLOR\b", "u_b4u_background_color");
        if (result.IndexOf("vec3 paletteColor", StringComparison.Ordinal) >= 0
            && result.IndexOf("uniform vec3 u_palette_0", StringComparison.Ordinal) < 0)
        {
            const string themedPalette = "uniform vec3 u_b4u_palette_0;\nuniform vec3 u_b4u_palette_1;\nuniform vec3 u_b4u_palette_2;\nuniform vec3 u_b4u_palette_3;\nuniform vec3 u_b4u_palette_4;\n\nvec3 paletteColor(float index) {\n    vec3 color = u_b4u_palette_0;\n    if (index < 0.5) color = u_b4u_palette_0;\n    else if (index < 1.5) color = u_b4u_palette_1;\n    else if (index < 2.5) color = u_b4u_palette_2;\n    else if (index < 3.5) color = u_b4u_palette_3;\n    vec3 themedColor = mix(color, u_b4u_palette_4, 0.18);\n    return mix(u_b4u_background_color, themedColor, 0.72);\n}";
            result = PaletteFunction.Replace(result, themedPalette, 1);
        }
        return result;
    }

    private static string ExpandObjectMacros(string source)
    {
        List<Tuple<string, string>> definitions = new();
        foreach (Match match in ObjectMacro.Matches(source))
        {
            string value = match.Groups[2].Value;
            int commentIndex = value.IndexOf("//", StringComparison.Ordinal);
            if (commentIndex >= 0) value = value.Substring(0, commentIndex);
            definitions.Add(Tuple.Create(match.Groups[1].Value, value.Trim()));
        }
        string result = ObjectMacro.Replace(source, string.Empty);
        for (int index = definitions.Count - 1; index >= 0; index--)
        {
            Tuple<string, string> definition = definitions[index];
            result = Regex.Replace(result, @"\b" + Regex.Escape(definition.Item1) + @"\b", "(" + definition.Item2 + ")");
        }
        return result;
    }

    private static bool IsEngineManagedUniform(string name) =>
        name is "u_time" or "iTime" or "u_resolution" or "iResolution" or "u_mouse" or "iMouse"
            or "u_b4u_theme_luminance"
            or "u_background_color" or "u_low_color" or "u_mid_color" or "u_high_color"
            or "u_flip_smoke_color" or "u_b4u_background_color"
            or "u_palette_0" or "u_palette_1" or "u_palette_2" or "u_palette_3" or "u_palette_4"
            or "u_b4u_palette_0" or "u_b4u_palette_1" or "u_b4u_palette_2" or "u_b4u_palette_3" or "u_b4u_palette_4";

    private static double[] ParseSuggestedValues(string comment, int componentCount, string name, out bool hasDefault)
    {
        double[] values = Enumerable.Repeat(1d, componentCount).ToArray();
        Match vector = DefaultVector.Match(comment);
        if (!vector.Success) vector = LegacySuggestedVector.Match(comment);
        MatchCollection matches;
        if (vector.Success) matches = Number.Matches(vector.Groups[1].Value);
        else
        {
            Match scalar = DefaultScalar.Match(comment);
            if (!scalar.Success) scalar = LegacySuggestedScalar.Match(comment);
            matches = scalar.Success ? Number.Matches(scalar.Groups[1].Value) : Number.Matches(string.Empty);
        }
        hasDefault = matches.Count > 0;
        for (int index = 0; index < Math.Min(componentCount, matches.Count); index++)
            if (double.TryParse(matches[index].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) values[index] = value;
        if (matches.Count == 0 && name.IndexOf("background", StringComparison.OrdinalIgnoreCase) >= 0)
            for (int index = 0; index < values.Length; index++) values[index] = 22d / 255d;
        return values;
    }

    private static (double? Minimum, double? Maximum) ParseSuggestedRange(string comment)
    {
        Match match = SuggestedRange.Match(comment);
        if (!match.Success
            || !double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double minimum)
            || !double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double maximum))
            return (null, null);
        return (minimum, maximum);
    }

    private static string ParseGroup(string comment)
    {
        Match match = GroupToken.Match(comment);
        if (!match.Success) return DefaultUniformGroup;
        string group = match.Groups[1].Value.Trim().Trim('"', '\'');
        return string.IsNullOrWhiteSpace(group) ? DefaultUniformGroup : group;
    }
}

/// <summary>Parsed authoring metadata for one uniform component.</summary>
public sealed class ParsedShaderUniform
{
    /// <summary>Initializes parsed uniform metadata.</summary>
    public ParsedShaderUniform(string displayName, double defaultValue, double minimum, double maximum,
        string uniformName, int componentIndex, int componentCount, bool hasExplicitDefault,
        bool hasExplicitRange, string group, string description, bool isIntegral)
    {
        DisplayName = displayName;
        DefaultValue = defaultValue;
        Minimum = minimum;
        Maximum = maximum;
        UniformName = uniformName;
        ComponentIndex = componentIndex;
        ComponentCount = componentCount;
        HasExplicitDefault = hasExplicitDefault;
        HasExplicitRange = hasExplicitRange;
        Group = group;
        Description = description;
        IsIntegral = isIntegral;
    }

    public string DisplayName { get; }
    public double DefaultValue { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public string UniformName { get; }
    public int ComponentIndex { get; }
    public int ComponentCount { get; }
    public bool HasExplicitDefault { get; }
    public bool HasExplicitRange { get; }
    /// <summary>Authored UI group, or <see cref="ShaderSourceAdapter.DefaultUniformGroup"/>.</summary>
    public string Group { get; }
    public string Description { get; }
    public bool IsIntegral { get; }
}
