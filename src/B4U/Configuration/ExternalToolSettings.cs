using B4U.Models;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace B4U.Configuration;

/// <summary>
/// Manages external tool definitions and their persistence.
/// </summary>
public class ExternalToolSettings
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Collection of external tool definitions.
    /// </summary>
    public List<ExternalToolDefinition> Tools { get; set; } = new();

    /// <summary>
    /// ID of the external tool that overrides the submit action.
    /// When set, submitting a changelist invokes this tool according to <see cref="SubmitOverrideBehavior"/>.
    /// </summary>
    public string? SubmitOverrideToolId { get; set; }

    /// <summary>
    /// Determines whether the submit override replaces native submit or gates native submit by exit code.
    /// </summary>
    public ExternalToolOverrideBehavior SubmitOverrideBehavior { get; set; } =
        ExternalToolOverrideBehavior.ReplaceNativeOperation;

    /// <summary>
    /// Path to the settings file. Not serialized.
    /// </summary>
    [JsonIgnore]
    public string FilePath { get; private set; } = string.Empty;

    /// <summary>
    /// Creates a new instance with the specified file path.
    /// </summary>
    public ExternalToolSettings(string filePath)
    {
        FilePath = filePath;
    }

    /// <summary>
    /// Parameterless constructor for JSON deserialization.
    /// </summary>
    public ExternalToolSettings()
    {
    }

    /// <summary>
    /// Saves the current settings to disk.
    /// </summary>
    public void Save()
    {
        string json = JsonSerializer.Serialize(this, SerializerOptions);
        File.WriteAllText(FilePath, json);
    }

    /// <summary>
    /// Loads settings from the specified file path, or creates a new instance if the file doesn't exist.
    /// </summary>
    public static ExternalToolSettings Load(string filePath)
    {
        if (!File.Exists(filePath))
        {
            var settings = new ExternalToolSettings(filePath);
            return settings;
        }

        string json = File.ReadAllText(filePath);
        var loaded = JsonSerializer.Deserialize<ExternalToolSettings>(json, SerializerOptions);
        
        if (loaded == null)
        {
            return new ExternalToolSettings(filePath);
        }

        loaded.FilePath = filePath;
        return loaded;
    }

    /// <summary>
    /// Reloads settings from disk, replacing current tool definitions.
    /// </summary>
    public void Reload()
    {
        if (!File.Exists(FilePath))
        {
            Tools.Clear();
            return;
        }

        string json = File.ReadAllText(FilePath);
        var loaded = JsonSerializer.Deserialize<ExternalToolSettings>(json, SerializerOptions);
        
        if (loaded != null)
        {
            Tools = loaded.Tools;
            SubmitOverrideToolId = loaded.SubmitOverrideToolId;
            SubmitOverrideBehavior = loaded.SubmitOverrideBehavior;
        }
    }
}
