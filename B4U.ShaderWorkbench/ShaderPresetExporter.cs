using System.Text.Json;

namespace B4U.ShaderWorkbench;

/// <summary>Writes a versioned shader-tuning handoff beside its source asset.</summary>
public interface IShaderPresetExporter
{
    /// <summary>Exports the current workbench state and returns the absolute preset path.</summary>
    string Export(ShaderPresetRequest request);
}

/// <summary>Opens exported workbench artifacts in the platform file manager.</summary>
public interface IWorkbenchShellService
{
    /// <summary>Reveals the directory containing the supplied file.</summary>
    void RevealFile(string path);
}

/// <summary>Input captured when a shader is ready for production handoff.</summary>
public sealed record ShaderPresetRequest(
    string RepositoryRoot,
    string ShaderName,
    string ShaderPath,
    string Source,
    double PreviewHeight,
    string PreviewMode,
    string Theme,
    IReadOnlyDictionary<string, ShaderPresetUniform> Uniforms);

/// <summary>Current and authored production values for one editable uniform component.</summary>
public sealed record ShaderPresetUniform(double Value, double Default, double Minimum, double Maximum, string Group);

/// <summary>Serializable, versioned production-handoff document.</summary>
public sealed record ShaderPresetDocument(
    int SchemaVersion,
    string Shader,
    string Asset,
    double PreviewHeight,
    string PreviewMode,
    string Theme,
    bool SourceMatchesAsset,
    IReadOnlyDictionary<string, ShaderPresetUniform> Uniforms);

/// <summary>JSON implementation of the shader preset exporter.</summary>
public sealed class ShaderPresetExporter : IShaderPresetExporter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    /// <inheritdoc />
    public string Export(ShaderPresetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string path = Path.ChangeExtension(request.ShaderPath, ".b4u-preset.json");
        string savedSource = File.Exists(request.ShaderPath) ? File.ReadAllText(request.ShaderPath) : string.Empty;
        string relativeAsset = Path.GetRelativePath(request.RepositoryRoot, request.ShaderPath).Replace('\\', '/');
        ShaderPresetDocument document = new(
            SchemaVersion: 3,
            Shader: request.ShaderName,
            Asset: relativeAsset,
            PreviewHeight: request.PreviewHeight,
            PreviewMode: request.PreviewMode,
            Theme: request.Theme,
            SourceMatchesAsset: string.Equals(savedSource, request.Source, StringComparison.Ordinal),
            Uniforms: request.Uniforms);

        File.WriteAllText(path, JsonSerializer.Serialize(document, SerializerOptions) + Environment.NewLine);
        return Path.GetFullPath(path);
    }
}

/// <summary>Default shell integration for revealing exported preset files.</summary>
public sealed class WorkbenchShellService : IWorkbenchShellService
{
    /// <inheritdoc />
    public void RevealFile(string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is null) return;

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = directory,
            UseShellExecute = true
        });
    }
}
