namespace B4U.Configuration;

internal sealed class AppSettings
{
    public AppSettings(string userDataFolder)
    {
        UserDataFolder = userDataFolder;
    }

    public string UserDataFolder { get; }
}
