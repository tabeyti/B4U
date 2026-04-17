using ReactiveUI;
using ReactiveUI.SourceGenerators;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;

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
    }

    public IReadOnlyList<ConnectionProfile> Connections => _connectionManager.AvailableConnections;

    public ConnectionProfile? ActiveConnection => _connectionManager.ActiveConnection;

    [Reactive] private string _connectionSummary = "Select a connection to initialize the shell.";

    [ReactiveCommand]
    private void ActivateConnection(ConnectionProfile profile)
    {
        _connectionManager.SetActiveConnection(profile);
        ConnectionSummary = $"Connected to {profile.DisplayName} on {profile.Port}";
        _notificationService.Publish(ConnectionSummary);
        this.RaisePropertyChanged(nameof(ActiveConnection));
    }
}
