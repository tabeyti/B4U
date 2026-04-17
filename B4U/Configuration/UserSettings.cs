namespace B4U.Configuration;

internal sealed class UserSettings
{
    public UserSettings(string settingsPath)
    {
        SettingsPath = settingsPath;
    }

    public string SettingsPath { get; }

    public string LastConnectionId { get; set; } = string.Empty;
}
