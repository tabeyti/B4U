using System;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Services.Base;

namespace B4U.Services.Tools;

public sealed class SwarmConfigurationResolver : ISwarmConfigurationResolver
{
    private const string SwarmApiVersion = "v11";

    private readonly Serilog.ILogger _logger;
    private readonly AppSettings _appSettings;
    private readonly UserSettings _userSettings;
    private readonly PerforceService _perforceService;
    private readonly SemaphoreSlim _configurationSemaphore = new(1, 1);

    private SwarmResolvedConfiguration _current = new();

    public SwarmConfigurationResolver(
        Serilog.ILogger logger,
        AppSettings appSettings,
        UserSettings userSettings,
        PerforceService perforceService)
    {
        _logger = logger;
        _appSettings = appSettings;
        _userSettings = userSettings;
        _perforceService = perforceService;
    }

    public async Task ResetAsync()
    {
        await _configurationSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            _current = new SwarmResolvedConfiguration();
        }
        finally
        {
            _configurationSemaphore.Release();
        }
    }

    public async Task<SwarmResolvedConfiguration> RefreshAsync(bool force)
    {
        string currentConnectionKey = BuildConnectionKey();
        await _configurationSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!force && string.Equals(currentConnectionKey, _current.ConnectionKey, StringComparison.Ordinal))
            {
                return _current;
            }

            SwarmSettings? appSwarmSettings = _appSettings.SwarmSettings;
            SwarmSettings? userSwarmSettings = _userSettings.SwarmSettings;
            string? resolvedAuthUser = !string.IsNullOrWhiteSpace(_perforceService.User)
                ? _perforceService.User
                : (!string.IsNullOrWhiteSpace(userSwarmSettings?.Username)
                    ? userSwarmSettings.Username
                    : appSwarmSettings?.Username);

            string? resolvedAuthTicket = null;
            string? resolvedAuthTicketSource = null;
            string? configuredOverrideTicket = userSwarmSettings?.Ticket?.Trim();
            if (!string.IsNullOrWhiteSpace(configuredOverrideTicket))
            {
                resolvedAuthTicket = configuredOverrideTicket;
                resolvedAuthTicketSource = "UserSettings.SwarmSettings.Ticket";
            }

            if (string.IsNullOrWhiteSpace(resolvedAuthTicket))
            {
                configuredOverrideTicket = appSwarmSettings?.Ticket?.Trim();
            }

            if (!string.IsNullOrWhiteSpace(configuredOverrideTicket))
            {
                resolvedAuthTicket = configuredOverrideTicket;
                resolvedAuthTicketSource = "SwarmSettings.Ticket";
            }

            string? discoveredServerUrl = null;
            if (!string.IsNullOrWhiteSpace(currentConnectionKey))
            {
                discoveredServerUrl = await _perforceService.GetSwarmUrlAsync().ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(resolvedAuthTicket))
                {
                    string? hostUnlockedTicket = await _perforceService.GetHostUnlockedLoginTicketAsync().ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(hostUnlockedTicket))
                    {
                        resolvedAuthTicket = hostUnlockedTicket;
                        resolvedAuthTicketSource = "p4 login -ap";
                    }
                }

                if (string.IsNullOrWhiteSpace(resolvedAuthTicket))
                {
                    string? loginTicket = await _perforceService.GetLoginTicketAsync().ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(loginTicket))
                    {
                        resolvedAuthTicket = loginTicket;
                        resolvedAuthTicketSource = "p4 ticket file";
                    }
                }
            }

            string? serverUrl = !string.IsNullOrWhiteSpace(discoveredServerUrl)
                ? discoveredServerUrl
                : appSwarmSettings?.ServerUrl;

            string? requestServerUrl = null;
            string? apiBaseUrl = null;
            AuthenticationHeaderValue? authorizationHeader = null;
            if (!string.IsNullOrWhiteSpace(serverUrl))
            {
                requestServerUrl = NormalizeLoopbackServerUrl(serverUrl);
                apiBaseUrl = requestServerUrl.TrimEnd('/') + $"/api/{SwarmApiVersion}/";
                if (!string.IsNullOrWhiteSpace(resolvedAuthUser) && !string.IsNullOrWhiteSpace(resolvedAuthTicket))
                {
                    string authValue = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{resolvedAuthUser}:{resolvedAuthTicket}"));
                    authorizationHeader = new AuthenticationHeaderValue("Basic", authValue);
                }
            }

            _current = new SwarmResolvedConfiguration
            {
                ConnectionKey = currentConnectionKey,
                DiscoveredServerUrl = discoveredServerUrl,
                ServerUrl = serverUrl,
                RequestServerUrl = requestServerUrl,
                ApiBaseUrl = apiBaseUrl,
                AuthorizationHeader = authorizationHeader,
                ResolvedAuthUser = resolvedAuthUser,
                ResolvedAuthTicket = resolvedAuthTicket,
                ResolvedAuthTicketSource = resolvedAuthTicketSource
            };

            if (!string.IsNullOrWhiteSpace(discoveredServerUrl))
            {
                _logger.Information("Resolved Swarm URL from Perforce property: {ServerUrl}", discoveredServerUrl);
            }

            if (!string.IsNullOrWhiteSpace(resolvedAuthUser) && !string.IsNullOrWhiteSpace(resolvedAuthTicket))
            {
                _logger.Debug(
                    "Configured Swarm auth for user {User} using ticket source {TicketSource}",
                    resolvedAuthUser,
                    resolvedAuthTicketSource ?? "<unknown>");
            }

            return _current;
        }
        finally
        {
            _configurationSemaphore.Release();
        }
    }

    private string BuildConnectionKey()
    {
        if (string.IsNullOrWhiteSpace(_perforceService.Port)
            || string.IsNullOrWhiteSpace(_perforceService.User)
            || string.IsNullOrWhiteSpace(_perforceService.Client))
        {
            return string.Empty;
        }

        return $"{_perforceService.Port}|{_perforceService.User}|{_perforceService.Client}";
    }

    private static string NormalizeLoopbackServerUrl(string serverUrl)
    {
        string trimmedServerUrl = serverUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmedServerUrl, UriKind.Absolute, out Uri? uri))
        {
            return trimmedServerUrl;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return trimmedServerUrl;
        }

        var builder = new UriBuilder(uri)
        {
            Host = "127.0.0.1"
        };

        return builder.Uri.ToString().TrimEnd('/');
    }
}
