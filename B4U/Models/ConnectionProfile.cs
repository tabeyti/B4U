namespace B4U.Models;

internal sealed class ConnectionProfile
{
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public required string Port { get; init; }

    public required string Workspace { get; init; }
}
