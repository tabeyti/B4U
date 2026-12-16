using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Embedded;
using B4U.Views.Dialogs;
using System;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates external-tool dialogs.
/// </summary>
public sealed class ExternalToolsDialogCoordinator : IExternalToolsDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly IExternalToolService _externalToolService;
    private readonly Func<IDialogService> _dialogServiceAccessor;
    private readonly IDialogHost _host;

    public ExternalToolsDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        IExternalToolService externalToolService,
        Func<IDialogService> dialogServiceAccessor,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _externalToolService = externalToolService ?? throw new ArgumentNullException(nameof(externalToolService));
        _dialogServiceAccessor = dialogServiceAccessor ?? throw new ArgumentNullException(nameof(dialogServiceAccessor));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task<bool> ShowExternalToolsDialogAsync()
    {
        try
        {
            _logger.Debug("Showing external tools dialog");

            ExternalToolsViewModel content = CreateEmbeddedViewModel();
            var viewModel = new ExternalToolsDialogViewModel(_logger, _notificationService, content);

            var options = new DialogOptions
            {
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = true,
                CanDragMove = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            _host.Show<ExternalToolsDialogView, ExternalToolsDialogViewModel>(viewModel, options);

            bool result = viewModel.DialogResult == true;
            _logger.Debug("External tools dialog closed, saved: {Result}", result);
            return result;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing external tools dialog");
            return false;
        }
    }

    internal ExternalToolsViewModel CreateEmbeddedViewModel()
    {
        return new ExternalToolsViewModel(_logger, _notificationService, _externalToolService, _dialogServiceAccessor());
    }
}
