namespace B4U.Services.Base;

/// <summary>
/// Persists opt-in, per-tool UI preferences in user settings.
/// </summary>
public interface IToolPreferenceService
{
    /// <summary>
    /// Returns whether preference persistence is enabled for the specified tool.
    /// </summary>
    /// <param name="toolId">Stable tool identifier.</param>
    /// <returns>True when preferences should be restored and saved.</returns>
    bool IsEnabled(string toolId);

    /// <summary>
    /// Enables or disables preference persistence for the specified tool.
    /// </summary>
    /// <param name="toolId">Stable tool identifier.</param>
    /// <param name="isEnabled">The new persistence opt-in state.</param>
    void SetEnabled(string toolId, bool isEnabled);

    /// <summary>
    /// Attempts to read a typed preference value.
    /// </summary>
    /// <typeparam name="T">The expected preference type.</typeparam>
    /// <param name="toolId">Stable tool identifier.</param>
    /// <param name="key">Stable preference key within the tool.</param>
    /// <param name="value">The restored value when present and valid.</param>
    /// <returns>True when a value was found and converted.</returns>
    bool TryGetValue<T>(string toolId, string key, out T? value);

    /// <summary>
    /// Persists a typed preference value.
    /// </summary>
    /// <typeparam name="T">The preference type.</typeparam>
    /// <param name="toolId">Stable tool identifier.</param>
    /// <param name="key">Stable preference key within the tool.</param>
    /// <param name="value">The value to persist.</param>
    void SetValue<T>(string toolId, string key, T value);
}
