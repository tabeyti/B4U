namespace B4U.Configuration.Base;

/// <summary>
/// Marker interface for tool settings classes.
/// Implement this interface for any tool-specific settings that should be persisted.
/// </summary>
public interface IToolSettings
{
    /// <summary>
    /// Resets all settings to their default values.
    /// </summary>
    void ResetToDefaults();
}
