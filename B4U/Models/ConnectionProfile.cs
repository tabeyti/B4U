namespace B4U.Models;

internal sealed class ConnectionProfile
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Port { get; set; } = string.Empty;

    public string Workspace { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}
