using System.Globalization;
using System.Text.RegularExpressions;

namespace B4U.ShaderWorkbench;

/// <summary>Adapts conventional Shadertoy-style GLSL into Skia runtime-effect SkSL.</summary>
public static partial class ShaderSourceAdapter
{
    public static string ToSkSl(string source)
    {
        string result = PreprocessorLine().Replace(source, string.Empty);
        result = PrecisionLine().Replace(result, string.Empty);
        result = ExpandObjectMacros(result);
        result = InjectThemeBindings(result);
        bool hasMainImage = result.Contains("void mainImage", StringComparison.Ordinal);
        if (hasMainImage) result = MainWrapper().Replace(result, string.Empty);
        result = result.Replace("texture2D(", "texture(", StringComparison.Ordinal);
        result = FwidthCall().Replace(result, "(1.0 / min(u_resolution.x, u_resolution.y))");
        if (hasMainImage)
        {
            result = MainImageDeclaration().Replace(result, string.Empty);
            result += "\nvec4 main(vec2 fragCoord) { vec4 color; mainImage(color, fragCoord); return color; }\n";
        }
        else
        {
            result = DirectMainSignature().Replace(result, "vec4 main(vec2 skFragCoord)", 1);
            result = result.Replace("gl_FragCoord.xy", "skFragCoord", StringComparison.Ordinal);
            result = result.Replace("gl_FragCoord", "vec4(skFragCoord, 0.0, 1.0)", StringComparison.Ordinal);
            result = FragmentColorAssignment().Replace(result, "return $1;");
        }

        return result;
    }

    private static string InjectThemeBindings(string source)
    {
        string result = BackgroundColorConstant().Replace(source, "uniform vec3 u_b4u_background_color;");
        result = Regex.Replace(result, @"\bBACKGROUND_COLOR\b", "u_b4u_background_color");
        if (result.Contains("vec3 paletteColor", StringComparison.Ordinal)
            && !result.Contains("uniform vec3 u_palette_0", StringComparison.Ordinal))
        {
            const string themedPalette = """
                uniform vec3 u_b4u_palette_0;
                uniform vec3 u_b4u_palette_1;
                uniform vec3 u_b4u_palette_2;
                uniform vec3 u_b4u_palette_3;
                uniform vec3 u_b4u_palette_4;

                vec3 paletteColor(float index) {
                    vec3 color = u_b4u_palette_0;
                    if (index < 0.5) color = u_b4u_palette_0;
                    else if (index < 1.5) color = u_b4u_palette_1;
                    else if (index < 2.5) color = u_b4u_palette_2;
                    else if (index < 3.5) color = u_b4u_palette_3;
                    vec3 themedColor = mix(color, u_b4u_palette_4, 0.18);
                    return mix(u_b4u_background_color, themedColor, 0.72);
                }
                """;
            result = PaletteFunction().Replace(result, themedPalette, 1);
        }
        return result;
    }

    private static string ExpandObjectMacros(string source)
    {
        List<(string Name, string Value)> definitions = [];
        foreach (Match match in ObjectMacro().Matches(source))
        {
            string value = match.Groups[2].Value;
            int commentIndex = value.IndexOf("//", StringComparison.Ordinal);
            if (commentIndex >= 0) value = value[..commentIndex];
            definitions.Add((match.Groups[1].Value, value.Trim()));
        }

        string result = ObjectMacro().Replace(source, string.Empty);
        for (int index = definitions.Count - 1; index >= 0; index--)
        {
            (string name, string value) = definitions[index];
            result = Regex.Replace(result, $@"\b{Regex.Escape(name)}\b", $"({value})");
        }
        return result;
    }

    public static IReadOnlyList<ShaderUniformViewModel> DiscoverScalarUniforms(string source)
    {
        List<ShaderUniformViewModel> uniforms = [];
        foreach (Match match in NumericUniform().Matches(source))
        {
            string type = match.Groups[1].Value;
            string name = match.Groups[2].Value;
            if (IsEngineManagedUniform(name)) continue;
            int componentCount = type == "float" ? 1 : type[^1] - '0';
            string comment = match.Groups[3].Value;
            double[] initialValues = ParseSuggestedValues(comment, componentCount, name);
            (double? suggestedMinimum, double? suggestedMaximum) = ParseSuggestedRange(comment);
            bool hasExplicitRange = suggestedMinimum.HasValue && suggestedMaximum.HasValue;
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
                initial = Math.Clamp(initial, minimum, maximum);
                string displayName = componentCount == 1 ? name : $"{name}.{"xyzw"[componentIndex]}";
                uniforms.Add(new ShaderUniformViewModel(displayName, initial, minimum, maximum, name, componentIndex, componentCount, hasExplicitRange));
            }
        }

        return uniforms;
    }

    /// <summary>Returns the declared uniform names in adapted SkSL source.</summary>
    public static IReadOnlySet<string> DiscoverUniformNames(string source)
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (Match match in UniformDeclaration().Matches(source)) names.Add(match.Groups[1].Value);
        return names;
    }

    private static bool IsEngineManagedUniform(string name)
    {
        return name is "u_time" or "iTime" or "u_resolution" or "iResolution" or "u_mouse" or "iMouse"
            or "u_background_color" or "u_low_color" or "u_mid_color" or "u_high_color"
            or "u_flip_smoke_color" or "u_b4u_background_color"
            or "u_palette_0" or "u_palette_1" or "u_palette_2" or "u_palette_3" or "u_palette_4"
            or "u_b4u_palette_0" or "u_b4u_palette_1" or "u_b4u_palette_2"
            or "u_b4u_palette_3" or "u_b4u_palette_4";
    }

    private static double[] ParseSuggestedValues(string comment, int componentCount, string name)
    {
        double[] values = Enumerable.Repeat(1d, componentCount).ToArray();
        Match vector = DefaultVector().Match(comment);
        if (!vector.Success) vector = LegacySuggestedVector().Match(comment);
        MatchCollection matches;
        if (vector.Success)
        {
            matches = Number().Matches(vector.Groups[1].Value);
        }
        else
        {
            Match scalar = DefaultScalar().Match(comment);
            if (!scalar.Success) scalar = LegacySuggestedScalar().Match(comment);
            matches = scalar.Success ? Number().Matches(scalar.Groups[1].Value) : Number().Matches(string.Empty);
        }
        for (int index = 0; index < Math.Min(componentCount, matches.Count); index++)
        {
            if (double.TryParse(matches[index].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) values[index] = value;
        }
        if (matches.Count == 0 && name.Contains("background", StringComparison.OrdinalIgnoreCase)) Array.Fill(values, 22d / 255d);
        return values;
    }

    private static (double? Minimum, double? Maximum) ParseSuggestedRange(string comment)
    {
        Match match = SuggestedRange().Match(comment);
        if (!match.Success
            || !double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double minimum)
            || !double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double maximum))
        {
            return (null, null);
        }
        return (minimum, maximum);
    }

    [GeneratedRegex(@"(?m)^\s*#(?:ifn?def|if|else|endif|version|extension)\b.*$")]
    private static partial Regex PreprocessorLine();
    [GeneratedRegex(@"(?m)^\s*precision\s+\w+\s+\w+\s*;\s*$")]
    private static partial Regex PrecisionLine();
    [GeneratedRegex(@"(?s)void\s+main\s*\(\s*\)\s*\{.*?gl_FragColor\s*=.*?;\s*\}")]
    private static partial Regex MainWrapper();
    [GeneratedRegex(@"(?m)^\s*void\s+mainImage\s*\([^;\r\n]+;\s*$")]
    private static partial Regex MainImageDeclaration();
    [GeneratedRegex(@"(?m)^\s*#define\s+(\w+)\s+([^\r\n]+)\r?$")]
    private static partial Regex ObjectMacro();
    [GeneratedRegex(@"\bvoid\s+main\s*\(\s*\)")]
    private static partial Regex DirectMainSignature();
    [GeneratedRegex(@"gl_FragColor\s*=\s*(.*?);", RegexOptions.Singleline)]
    private static partial Regex FragmentColorAssignment();
    [GeneratedRegex(@"\bfwidth\s*\([^()]+\)")]
    private static partial Regex FwidthCall();
    [GeneratedRegex(@"(?m)^\s*const\s+vec3\s+BACKGROUND_COLOR\s*=\s*[^;]+;[^\r\n]*$")]
    private static partial Regex BackgroundColorConstant();
    [GeneratedRegex(@"(?s)vec3\s+paletteColor\s*\(\s*float\s+index\s*\)\s*\{.*?\r?\n\}")]
    private static partial Regex PaletteFunction();
    [GeneratedRegex(@"(?m)^\s*uniform\s+(float|vec[234])\s+(\w+)\s*;\s*(?://\s*(.*))?$")]
    private static partial Regex NumericUniform();
    [GeneratedRegex(@"default\s*\(\s*vec[234]\s*\(([^)]+)\)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex DefaultVector();
    [GeneratedRegex(@"~\s*vec[234]\s*\(([^)]+)\)")]
    private static partial Regex LegacySuggestedVector();
    [GeneratedRegex(@"default\s*\(\s*([-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex DefaultScalar();
    [GeneratedRegex(@"~\s*([-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?)")]
    private static partial Regex LegacySuggestedScalar();
    [GeneratedRegex(@"(?m)^\s*uniform\s+\w+\s+(\w+)\s*;")]
    private static partial Regex UniformDeclaration();
    [GeneratedRegex(@"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")]
    private static partial Regex Number();
    [GeneratedRegex(@"range\(\s*([-+]?(?:\d+\.?\d*|\.\d+))\s*,\s*([-+]?(?:\d+\.?\d*|\.\d+))\s*\)")]
    private static partial Regex SuggestedRange();
}
