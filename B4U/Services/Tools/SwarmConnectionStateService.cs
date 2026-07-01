using System.Threading.Tasks;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal sealed class SwarmConnectionStateService : ISwarmConnectionState
{
    private readonly ISwarmRequestContext _context;

    public SwarmConnectionStateService(ISwarmRequestContext context)
    {
        _context = context;
    }

    public bool IsConfigured => _context.IsConfigured;

    public string? ServerUrl => _context.ServerUrl;

    public Task ResetForConnectionChangeAsync() =>
        _context.ResetForConnectionChangeAsync();

    public Task RefreshConfigurationAsync() =>
        _context.RefreshConfigurationAsync();
}
