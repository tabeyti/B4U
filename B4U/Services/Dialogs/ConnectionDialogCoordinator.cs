using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Embedded;
using B4U.Views.Dialogs;
using System;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates connection-management dialogs.
/// </summary>
public sealed class ConnectionDialogCoordinator : IConnectionDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly ConnectionManager _connectionManager;
    private readonly Func<IDialogService> _dialogServiceAccessor;
    private readonly IDialogHost _host;

    public ConnectionDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        ConnectionManager connectionManager,
        Func<IDialogService> dialogServiceAccessor,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
        _dialogServiceAccessor = dialogServiceAccessor ?? throw new ArgumentNullException(nameof(dialogServiceAccessor));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task ShowConnectionManagerDialogAsync()
    {
        try
        {
            _logger.Debug("Showing connection manager dialog");

            ConnectionManagerViewModel content = CreateEmbeddedViewModel();
            var viewModel = new ConnectionManagerDialogViewModel(_logger, _notificationService, content);

            var options = new DialogOptions
            {
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = true,
                CanDragMove = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            await _host.ShowModalAsync<ConnectionManagerDialogView, ConnectionManagerDialogViewModel>(viewModel, options);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing connection manager dialog");
        }
    }

    internal ConnectionManagerViewModel CreateEmbeddedViewModel()
    {
        return new ConnectionManagerViewModel(_logger, _notificationService, _connectionManager, _dialogServiceAccessor());
    }
}
