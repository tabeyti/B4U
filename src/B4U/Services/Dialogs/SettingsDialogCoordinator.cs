using B4U.Configuration;
using B4U.Perforce;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.Views.Dialogs;
using System;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates the application settings dialog.
/// </summary>
public sealed class SettingsDialogCoordinator : ISettingsDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly UserSettings _userSettings;
    private readonly IAutoRefreshService _autoRefreshService;
    private readonly PerforceService _perforceService;
    private readonly IContextMenuRegistry _contextMenuRegistry;
    private readonly IContextMenuSettingsService _contextMenuSettingsService;
    private readonly Func<IToolCatalogService?> _toolCatalogServiceAccessor;
    private readonly DiagnosticsTelemetryService _diagnosticsTelemetryService;
    private readonly IDialogHost _host;

    public SettingsDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        UserSettings userSettings,
        IAutoRefreshService autoRefreshService,
        PerforceService perforceService,
        IContextMenuRegistry contextMenuRegistry,
        IContextMenuSettingsService contextMenuSettingsService,
        Func<IToolCatalogService?> toolCatalogServiceAccessor,
        DiagnosticsTelemetryService diagnosticsTelemetryService,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _userSettings = userSettings ?? throw new ArgumentNullException(nameof(userSettings));
        _autoRefreshService = autoRefreshService ?? throw new ArgumentNullException(nameof(autoRefreshService));
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        _contextMenuRegistry = contextMenuRegistry ?? throw new ArgumentNullException(nameof(contextMenuRegistry));
        _contextMenuSettingsService = contextMenuSettingsService ?? throw new ArgumentNullException(nameof(contextMenuSettingsService));
        _toolCatalogServiceAccessor = toolCatalogServiceAccessor ?? throw new ArgumentNullException(nameof(toolCatalogServiceAccessor));
        _diagnosticsTelemetryService = diagnosticsTelemetryService ?? throw new ArgumentNullException(nameof(diagnosticsTelemetryService));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task<bool> ShowSettingsDialogAsync()
    {
        try
        {
            _logger.Debug("Showing settings dialog");

            SettingsDialogViewModel viewModel = CreateViewModel();

            var options = new DialogOptions
            {
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = true,
                CanDragMove = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            await _host.ShowModalAsync<SettingsDialogView, SettingsDialogViewModel>(viewModel, options);

            bool result = viewModel.DialogResult == true;
            if (!result)
            {
                viewModel.RestoreAppearanceAndAnimationSettings();
            }

            _logger.Debug("Settings dialog closed, saved: {Result}", result);
            return result;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing settings dialog");
            return false;
        }
    }

    internal SettingsDialogViewModel CreateViewModel()
    {
        return new SettingsDialogViewModel(
            _userSettings,
            _autoRefreshService,
            _perforceService,
            _contextMenuRegistry,
            _contextMenuSettingsService,
            _toolCatalogServiceAccessor(),
            _notificationService,
            _diagnosticsTelemetryService,
            _logger);
    }
}
