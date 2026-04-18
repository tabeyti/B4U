using ReactiveUI;
using ReactiveUI.SourceGenerators;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using System.Reactive.Linq;

namespace B4U.ViewModels.Tools;

internal sealed partial class ConnectionsToolViewModel : ToolViewModelBase
{
    private readonly ConnectionManager _connectionManager;
    private readonly INotificationService _notificationService;

    public ConnectionsToolViewModel(ConnectionManager connectionManager, INotificationService notificationService)
        : base("Connections", "Connections")
    {
        _connectionManager = connectionManager;
        _notificationService = notificationService;

        this.WhenAnyValue(_ => _connectionManager.ActiveConnection)
            .Subscribe(activeConnection =>
            {
                ConnectionSummary = activeConnection is null
                    ? "No connection selected."
                    : $"Active connection: {activeConnection.DisplayName} ({activeConnection.Workspace})";
                this.RaisePropertyChanged(nameof(ActiveConnection));
            });
    }

    public IReadOnlyList<ConnectionProfile> Connections => _connectionManager.AvailableConnections;

    public ConnectionProfile? ActiveConnection => _connectionManager.ActiveConnection;

    [Reactive] private string _connectionSummary = "Select a connection to initialize the shell.";

    [ReactiveCommand]
    private void ActivateConnection(ConnectionProfile profile)
    {
        _connectionManager.SetActiveConnection(profile);
        _notificationService.Publish($"Connected to {profile.DisplayName} on {profile.Port}");
    }
}
