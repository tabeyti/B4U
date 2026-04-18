using B4U.Models;
using System.Text.Json;

namespace B4U.Configuration;

internal sealed class UserSettings
{
    public UserSettings(string settingsPath)
    {
        SettingsPath = settingsPath;
    }

    public string SettingsPath { get; }

    public List<ConnectionProfile> Connections { get; set; } = [];

    public string LastConnectionId { get; set; } = string.Empty;

    public void Save()
    {
        File.WriteAllText(
            SettingsPath,
            JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
