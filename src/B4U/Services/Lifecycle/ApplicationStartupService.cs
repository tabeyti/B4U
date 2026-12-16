using System.Threading.Tasks;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Lifecycle;

/// <summary>
/// Performs application startup initialization after composition is complete.
/// </summary>
public class ApplicationStartupService : IApplicationStartupService
{
    private readonly ILogger _logger;
    private readonly ConnectionManager _connectionManager;
    private readonly IOnboardingService _onboardingService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationStartupService"/> class.
    /// </summary>
    public ApplicationStartupService(
        ILogger logger,
        ConnectionManager connectionManager,
        IOnboardingService onboardingService)
    {
        _logger = logger;
        _connectionManager = connectionManager;
        _onboardingService = onboardingService;
    }

    /// <inheritdoc />
    public async Task StartAsync()
    {
        await _connectionManager.InitializeAsync();
        if (_connectionManager.ActiveConnection == null)
        {
            _logger.Information("No active Perforce connection configured at startup");
        }

        await _onboardingService.ShowStartupOnboardingAsync();
    }
}
