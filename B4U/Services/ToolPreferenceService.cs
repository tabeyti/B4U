using System;
using System.Text.Json;
using B4U.Configuration;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Stores opt-in tool preferences inside <see cref="UserSettings"/>.
/// </summary>
public sealed class ToolPreferenceService : IToolPreferenceService
{
    private readonly UserSettings _userSettings;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ToolPreferenceService"/> class.
    /// </summary>
    /// <param name="userSettings">The user settings persistence root.</param>
    /// <param name="logger">The logger used for preference diagnostics.</param>
    public ToolPreferenceService(UserSettings userSettings, ILogger logger)
    {
        _userSettings = userSettings;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsEnabled(string toolId)
    {
        bool isEnabled = !string.IsNullOrWhiteSpace(toolId)
               && _userSettings.ToolPreferences.TryGetValue(toolId, out ToolPreferenceSet? preferences)
               && preferences.IsEnabled;
        _logger.Debug("Tool preference persistence state ToolId={ToolId} IsEnabled={IsEnabled}", toolId, isEnabled);
        return isEnabled;
    }

    /// <inheritdoc />
    public void SetEnabled(string toolId, bool isEnabled)
    {
        if (string.IsNullOrWhiteSpace(toolId))
        {
            return;
        }

        ToolPreferenceSet preferences = GetOrCreate(toolId);
        preferences.IsEnabled = isEnabled;
        _userSettings.Save();
        _logger.Information("Tool preference persistence {State} for {ToolId}", isEnabled ? "enabled" : "disabled", toolId);
    }

    /// <inheritdoc />
    public bool TryGetValue<T>(string toolId, string key, out T? value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(toolId)
            || string.IsNullOrWhiteSpace(key)
            || !_userSettings.ToolPreferences.TryGetValue(toolId, out ToolPreferenceSet? preferences)
            || !preferences.Values.TryGetValue(key, out JsonElement element))
        {
            _logger.Debug("Tool preference not found ToolId={ToolId} Key={PreferenceKey}", toolId, key);
            return false;
        }

        try
        {
            value = element.Deserialize<T>();
            _logger.Debug(
                "Tool preference restored ToolId={ToolId} Key={PreferenceKey} Type={PreferenceType} Value={PreferenceValue}",
                toolId,
                key,
                typeof(T).Name,
                value);
            return true;
        }
        catch (JsonException ex)
        {
            _logger.Warning(ex, "Tool preference JSON was invalid ToolId={ToolId} Key={PreferenceKey} Type={PreferenceType}", toolId, key, typeof(T).Name);
            return false;
        }
        catch (NotSupportedException ex)
        {
            _logger.Warning(ex, "Tool preference type was not supported ToolId={ToolId} Key={PreferenceKey} Type={PreferenceType}", toolId, key, typeof(T).Name);
            return false;
        }
    }

    /// <inheritdoc />
    public void SetValue<T>(string toolId, string key, T value)
    {
        if (string.IsNullOrWhiteSpace(toolId) || string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        ToolPreferenceSet preferences = GetOrCreate(toolId);
        preferences.Values[key] = JsonSerializer.SerializeToElement(value);
        _userSettings.Save();
        _logger.Debug(
            "Tool preference saved ToolId={ToolId} Key={PreferenceKey} Type={PreferenceType} Value={PreferenceValue}",
            toolId,
            key,
            typeof(T).Name,
            value);
    }

    private ToolPreferenceSet GetOrCreate(string toolId)
    {
        if (_userSettings.ToolPreferences.TryGetValue(toolId, out ToolPreferenceSet? preferences))
        {
            return preferences;
        }

        preferences = new ToolPreferenceSet();
        _userSettings.ToolPreferences[toolId] = preferences;
        return preferences;
    }
}
