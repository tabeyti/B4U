using B4U.Configuration;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.Views.Dialogs;
using System;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates icon customization dialogs.
/// </summary>
public sealed class IconEditorDialogCoordinator : IIconEditorDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly UserSettings _userSettings;
    private readonly IUiCustomizationService _uiCustomizationService;
    private readonly IDialogHost _host;

    public IconEditorDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        UserSettings userSettings,
        IUiCustomizationService uiCustomizationService,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _userSettings = userSettings ?? throw new ArgumentNullException(nameof(userSettings));
        _uiCustomizationService = uiCustomizationService ?? throw new ArgumentNullException(nameof(uiCustomizationService));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task ShowIconEditorDialogAsync()
    {
        try
        {
            _logger.Debug("Showing icon editor dialog");

            var viewModel = new IconEditorDialogViewModel(
                _logger,
                _notificationService,
                _userSettings,
                _uiCustomizationService);

            var options = new DialogOptions
            {
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = true,
                CanDragMove = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            await _host.ShowModalAsync<IconEditorDialogView, IconEditorDialogViewModel>(viewModel, options);
            _logger.Debug("Icon editor dialog closed");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing icon editor dialog");
        }
    }
}
