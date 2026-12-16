using System.Net.Http.Headers;

namespace B4U.Services.Tools;

public sealed class SwarmResolvedConfiguration
{
    public string ConnectionKey { get; init; } = string.Empty;
    public string? DiscoveredServerUrl { get; init; }
    public string? ServerUrl { get; init; }
    public string? RequestServerUrl { get; init; }
    public string? ApiBaseUrl { get; init; }
    public AuthenticationHeaderValue? AuthorizationHeader { get; init; }
    public string? ResolvedAuthUser { get; init; }
    public string? ResolvedAuthTicket { get; init; }
    public string? ResolvedAuthTicketSource { get; init; }
}
