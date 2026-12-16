using B4U.Perforce;
using Serilog;

namespace B4U.Seeding.Services;

internal sealed class SeederPerforceClientFactory
{
    private readonly Configuration.SeedSettings _settings;
    private readonly ILogger _logger;

    public SeederPerforceClientFactory(Configuration.SeedSettings settings, ILogger logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public async Task<PerforceService> CreateBootstrapAsync()
    {
        return await CreateAuthenticatedAsync(_settings.Connection.AdminClient).ConfigureAwait(false);
    }

    public async Task<PerforceService> CreateAuthenticatedAsync(string client)
    {
        var service = new PerforceService(_logger)
        {
            Port = _settings.Connection.Port,
            User = _settings.Connection.AdminUser,
            Client = client,
            Password = _settings.Connection.Password
        };

        if (!string.IsNullOrWhiteSpace(_settings.Connection.Password))
        {
            _ = await service.LoginAsync(_settings.Connection.Password).ConfigureAwait(false);
        }
        else
        {
            string? ticket = await service.GetLoginTicketAsync().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(ticket))
            {
                service.Password = ticket;
            }
        }

        return service;
    }
}
