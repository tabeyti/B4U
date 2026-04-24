using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// ViewModel for managing Perforce connections.
/// </summary>
public partial class ConnectionManagerDialogViewModel : DialogViewModelBase
{
    private readonly ConnectionManager _connectionManager;

    [Reactive] private ConnectionInfo? _selectedConnection;
    [Reactive] private string _connectionName = string.Empty;
    [Reactive] private string _port = string.Empty;
    [Reactive] private string _user = string.Empty;
    [Reactive] private string _client = string.Empty;
    [Reactive] private string? _password;
    [Reactive] private string? _statusMessage;
    [Reactive] private bool _isStatusError;

    public ObservableCollection<ConnectionInfo> Connections => _connectionManager.AvailableConnections;

    public ConnectionInfo? ActiveConnection => _connectionManager.ActiveConnection;

    public string ActiveConnectionDisplay => ActiveConnection?.DisplayName ?? "None";

    public ReactiveCommand<Unit, Unit> AddConnectionCommand { get; }
    public ReactiveCommand<Unit, Unit> UpdateConnectionCommand { get; }
    public ReactiveCommand<Unit, Unit> TestConnectionCommand { get; }
    public ReactiveCommand<Unit, Unit> RemoveConnectionCommand { get; }
    public ReactiveCommand<Unit, Unit> ActivateConnectionCommand { get; }

    public ConnectionManagerDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        ConnectionManager connectionManager)
        : base(logger, notificationService)
    {
        _connectionManager = connectionManager;

        var canExecuteWhenIdle = this.WhenAnyValue(x => x.IsWorking, working => !working);
        AddConnectionCommand = ReactiveCommand.CreateFromTask(AddConnectionAsync, canExecuteWhenIdle);
        UpdateConnectionCommand = ReactiveCommand.CreateFromTask(UpdateConnectionAsync, canExecuteWhenIdle);
        TestConnectionCommand = ReactiveCommand.CreateFromTask(TestConnectionAsync, canExecuteWhenIdle);
        RemoveConnectionCommand = ReactiveCommand.CreateFromTask(RemoveConnectionAsync, canExecuteWhenIdle);
        ActivateConnectionCommand = ReactiveCommand.CreateFromTask(ActivateConnectionAsync, canExecuteWhenIdle);

        this.WhenAnyValue(x => x.SelectedConnection)
            .Subscribe(OnSelectedConnectionChanged);

        _connectionManager.WhenAnyValue(x => x.ActiveConnection)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(ActiveConnection));
                this.RaisePropertyChanged(nameof(ActiveConnectionDisplay));
            });

        if (Connections.Count > 0)
        {
            SelectedConnection = _connectionManager.ActiveConnection ?? Connections[0];
        }
    }

    private void OnSelectedConnectionChanged(ConnectionInfo? connection)
    {
        if (connection == null)
        {
            return;
        }

        ConnectionName = connection.Name;
        Port = connection.Port;
        User = connection.User;
        Client = connection.Client;
        Password = connection.Password;
        StatusMessage = null;
    }

    private static bool ValidateRequiredFields(string name, string port, string user, string client) =>
        !string.IsNullOrWhiteSpace(name)
        && !string.IsNullOrWhiteSpace(port)
        && !string.IsNullOrWhiteSpace(user)
        && !string.IsNullOrWhiteSpace(client);

    private async Task AddConnectionAsync()
    {
        if (!ValidateRequiredFields(ConnectionName, Port, User, Client))
        {
            IsStatusError = true;
            StatusMessage = "Name, server, user, and workspace are required.";
            return;
        }

        try
        {
            IsWorking = true;
            bool success = await _connectionManager.AddConnectionAsync(ConnectionName.Trim(), Port.Trim(), User.Trim(), Client.Trim(), Password);
            if (!success)
            {
                IsStatusError = true;
                StatusMessage = "Failed to add connection. Verify values and test connectivity.";
                return;
            }

            ConnectionInfo? created = Connections.LastOrDefault(connection =>
                string.Equals(connection.Name, ConnectionName.Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals(connection.Port, Port.Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals(connection.User, User.Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals(connection.Client, Client.Trim(), StringComparison.OrdinalIgnoreCase));

            if (created != null)
            {
                SelectedConnection = created;
            }

            IsStatusError = false;
            StatusMessage = "Connection added successfully.";
            this.RaisePropertyChanged(nameof(ActiveConnection));
            this.RaisePropertyChanged(nameof(ActiveConnectionDisplay));
        }
        finally
        {
            IsWorking = false;
        }
    }

    private async Task UpdateConnectionAsync()
    {
        if (SelectedConnection == null)
        {
            IsStatusError = true;
            StatusMessage = "Select a connection to update.";
            return;
        }

        if (!ValidateRequiredFields(ConnectionName, Port, User, Client))
        {
            IsStatusError = true;
            StatusMessage = "Name, server, user, and workspace are required.";
            return;
        }

        try
        {
            IsWorking = true;
            bool success = await _connectionManager.UpdateConnectionAsync(
                SelectedConnection,
                ConnectionName.Trim(),
                Port.Trim(),
                User.Trim(),
                Client.Trim(),
                Password);

            if (!success)
            {
                IsStatusError = true;
                StatusMessage = "Failed to update connection.";
                return;
            }

            IsStatusError = false;
            StatusMessage = $"Connection '{ConnectionName}' updated successfully.";
            this.RaisePropertyChanged(nameof(ActiveConnection));
            this.RaisePropertyChanged(nameof(ActiveConnectionDisplay));
        }
        finally
        {
            IsWorking = false;
        }
    }

    private async Task TestConnectionAsync()
    {
        if (!ValidateRequiredFields(ConnectionName, Port, User, Client))
        {
            IsStatusError = true;
            StatusMessage = "Name, server, user, and workspace are required before testing.";
            return;
        }

        try
        {
            IsWorking = true;
            var candidate = new ConnectionInfo(ConnectionName.Trim(), Port.Trim(), User.Trim(), Client.Trim(), Password);
            ConnectionTestResult result = await _connectionManager.TestConnectionAsync(candidate);
            IsStatusError = !result.IsSuccess;
            StatusMessage = result.IsSuccess
                ? "Connection test succeeded."
                : $"Connection test failed: {result.ErrorMessage}";
        }
        finally
        {
            IsWorking = false;
        }
    }

    private async Task ActivateConnectionAsync()
    {
        if (SelectedConnection == null)
        {
            IsStatusError = true;
            StatusMessage = "Select a connection to activate.";
            return;
        }

        try
        {
            IsWorking = true;
            bool success = await _connectionManager.SwitchToConnectionAsync(SelectedConnection);
            IsStatusError = !success;
            StatusMessage = success
                ? $"Active connection set to '{SelectedConnection.Name}'."
                : $"Failed to activate '{SelectedConnection.Name}'.";
            this.RaisePropertyChanged(nameof(ActiveConnection));
            this.RaisePropertyChanged(nameof(ActiveConnectionDisplay));
        }
        finally
        {
            IsWorking = false;
        }
    }

    private Task RemoveConnectionAsync()
    {
        if (SelectedConnection == null)
        {
            IsStatusError = true;
            StatusMessage = "Select a connection to remove.";
            return Task.CompletedTask;
        }

        string removedName = SelectedConnection.Name;
        _connectionManager.RemoveConnection(SelectedConnection);

        SelectedConnection = _connectionManager.ActiveConnection ?? Connections.FirstOrDefault();
        IsStatusError = false;
        StatusMessage = $"Removed connection '{removedName}'.";
        this.RaisePropertyChanged(nameof(ActiveConnection));
        this.RaisePropertyChanged(nameof(ActiveConnectionDisplay));
        return Task.CompletedTask;
    }

}
