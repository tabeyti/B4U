using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using System.Threading.Tasks;
using B4U.Services.Base;
using B4U.Services.Dialogs;
using B4U.ViewModels.Dialogs;
using B4U.Views.Dialogs;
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
    private readonly IAccessKeyService _accessKeyService;
    private readonly IDialogHost _dialogHost;
    private readonly INotificationService _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationStartupService"/> class.
    /// </summary>
    public ApplicationStartupService(
        ILogger logger,
        ConnectionManager connectionManager,
        IOnboardingService onboardingService,
        IAccessKeyService accessKeyService,
        IDialogHost dialogHost,
        INotificationService notificationService)
    {
        _logger = logger;
        _connectionManager = connectionManager;
        _onboardingService = onboardingService;
        _accessKeyService = accessKeyService;
        _dialogHost = dialogHost;
        _notificationService = notificationService;
    }

    /// <inheritdoc />
    public async Task StartAsync()
    {
        bool hasAccess = await EnsureAccessKeyAsync();
        if (!hasAccess)
        {
            _logger.Information("Application startup stopped because no valid access key was provided");
            Shutdown();
            return;
        }

        await _connectionManager.InitializeAsync();
        if (_connectionManager.ActiveConnection == null)
        {
            _logger.Information("No active Perforce connection configured at startup");
        }

        await _onboardingService.ShowStartupOnboardingAsync();
    }

    private async Task<bool> EnsureAccessKeyAsync()
    {
        if (_accessKeyService.HasValidAccessKey())
        {
            return true;
        }

        _logger.Information("No valid B4U access key found; prompting user");
        var viewModel = new AccessKeyDialogViewModel(_accessKeyService, _logger, _notificationService);
        bool? result = await _dialogHost.ShowDialogWithResultAsync<AccessKeyDialogView, AccessKeyDialogViewModel, bool?>(
            viewModel,
            DialogOptionsFactory.CreateDialogOptions(canResize: false),
            _ => true).ConfigureAwait(false);

        return result == true;
    }

    private static void Shutdown()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }
}
