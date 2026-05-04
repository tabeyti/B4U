using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using B4U.ViewModels.Tools;
using Serilog;

namespace B4U.Services.Lifecycle;

/// <summary>
/// Performs application startup initialization after composition is complete.
/// </summary>
public class ApplicationStartupService : IApplicationStartupService
{
    private readonly ILogger _logger;
    private readonly ConnectionManager _connectionManager;
    private readonly PendingViewModel _pendingViewModel;
    private readonly NavToolViewModel _navToolViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationStartupService"/> class.
    /// </summary>
    public ApplicationStartupService(
        ILogger logger,
        ConnectionManager connectionManager,
        PendingViewModel pendingViewModel,
        NavToolViewModel navToolViewModel)
    {
        _logger = logger;
        _connectionManager = connectionManager;
        _pendingViewModel = pendingViewModel;
        _navToolViewModel = navToolViewModel;
    }

    /// <inheritdoc />
    public async Task StartAsync()
    {
        await _connectionManager.InitializeAsync();
        if (_connectionManager.ActiveConnection == null)
        {
            _logger.Information("No active Perforce connection configured at startup");
            return;
        }

        var pendingViewTask = _pendingViewModel.Initialize();
        var depotTreeTask = _navToolViewModel.Initialize();
        await Task.WhenAll(pendingViewTask, depotTreeTask);
    }
}
