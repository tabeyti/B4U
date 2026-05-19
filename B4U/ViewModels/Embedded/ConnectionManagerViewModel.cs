using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;
using Avalonia;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using Ursa.Controls;

namespace B4U.ViewModels.Embedded;

/// <summary>
/// Reusable connection manager content that can be hosted inside dialogs or embedded in other views.
/// </summary>
public partial class ConnectionManagerViewModel : ViewModelBase
{
    private readonly ConnectionManager _connectionManager;
    private readonly IDialogService _dialogService;
    private readonly INotificationService _notificationService;

    [Reactive] private ConnectionInfo? _selectedConnection;
    [Reactive] private string _connectionName = string.Empty;
    [Reactive] private string _port = string.Empty;
    [Reactive] private string _user = string.Empty;
    [Reactive] private string _client = string.Empty;
    [Reactive] private string? _password;
    [Reactive] private string? _statusMessage;
    [Reactive] private bool _isStatusError;
    [Reactive] private bool _isWorking;
    [Reactive] private bool _isEmbeddedHost;

    /// <summary>
    /// Gets the live connection list managed by the connection manager service.
    /// </summary>
    public ObservableCollection<ConnectionInfo> Connections => _connectionManager.AvailableConnections;

    /// <summary>
    /// Gets the active connection.
    /// </summary>
    public ConnectionInfo? ActiveConnection => _connectionManager.ActiveConnection;

    /// <summary>
    /// Gets a display string for the active connection.
    /// </summary>
    public string ActiveConnectionDisplay => ActiveConnection?.DisplayName ?? "None";

    /// <summary>
    /// Gets root margin used by host contexts such as onboarding.
    /// </summary>
    public Thickness RootMargin => IsEmbeddedHost ? new Thickness(0, 8, 0, 0) : new Thickness(0);

    /// <summary>
    /// Gets header spacing tuned for host context.
    /// </summary>
    public Thickness HeaderPadding => IsEmbeddedHost ? new Thickness(0, 6, 0, 10) : new Thickness(0, 0, 0, 4);

    /// <summary>
    /// Adds a new connection using the fields from the editor panel.
    /// </summary>
    public ReactiveCommand<Unit, Unit> AddConnectionCommand { get; }

    /// <summary>
    /// Updates the selected connection using the fields from the editor panel.
    /// </summary>
    public ReactiveCommand<Unit, Unit> UpdateConnectionCommand { get; }

    /// <summary>
    /// Tests the current editor fields against the connection manager.
    /// </summary>
    public ReactiveCommand<Unit, Unit> TestConnectionCommand { get; }

    /// <summary>
    /// Removes the selected connection.
    /// </summary>
    public ReactiveCommand<Unit, Unit> RemoveConnectionCommand { get; }

    /// <summary>
    /// Activates the selected connection.
    /// </summary>
    public ReactiveCommand<Unit, Unit> ActivateConnectionCommand { get; }

    /// <summary>
    /// Imports connection settings from P4V.
    /// </summary>
    public ReactiveCommand<Unit, Unit> ImportFromP4VCommand { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionManagerViewModel"/> class.
    /// </summary>
    public ConnectionManagerViewModel(
        ILogger logger,
        INotificationService notificationService,
        ConnectionManager connectionManager,
        IDialogService dialogService)
    {
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

        var canExecuteWhenIdle = this.WhenAnyValue(x => x.IsWorking, working => !working);
        AddConnectionCommand = ReactiveCommand.CreateFromTask(AddConnectionAsync, canExecuteWhenIdle);
        UpdateConnectionCommand = ReactiveCommand.CreateFromTask(UpdateConnectionAsync, canExecuteWhenIdle);
        TestConnectionCommand = ReactiveCommand.CreateFromTask(TestConnectionAsync, canExecuteWhenIdle);
        RemoveConnectionCommand = ReactiveCommand.CreateFromTask(RemoveConnectionAsync, canExecuteWhenIdle);
        ActivateConnectionCommand = ReactiveCommand.CreateFromTask(ActivateConnectionAsync, canExecuteWhenIdle);
        ImportFromP4VCommand = ReactiveCommand.CreateFromTask(ImportFromP4VAsync, canExecuteWhenIdle);

        this.WhenAnyValue(x => x.SelectedConnection)
            .Subscribe(OnSelectedConnectionChanged);

        this.WhenAnyValue(x => x.IsEmbeddedHost)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(RootMargin));
                this.RaisePropertyChanged(nameof(HeaderPadding));
            });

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

    private async Task ImportFromP4VAsync()
    {
        string? defaultPath = _connectionManager.GetDefaultP4VConnectionsPath();
        string? selectedPath = null;

        if (!string.IsNullOrWhiteSpace(defaultPath))
        {
            bool useDefault = await _dialogService.ShowConfirmationAsync(
                $"Found P4V settings at:\n{defaultPath}\n\nUse this file? (No to browse for another)",
                "P4V Settings Detected",
                MessageBoxIcon.Success);

            if (useDefault)
            {
                selectedPath = defaultPath;
            }
            else
            {
                selectedPath = await _dialogService.ShowOpenFileDialogAsync(
                    "Select P4V Settings File",
                    new[] { "*.xml" });
            }
        }
        else
        {
            selectedPath = await _dialogService.ShowOpenFileDialogAsync(
                "Select P4V Settings File",
                new[] { "*.xml" });
        }

        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        ConnectionImportResult result = _connectionManager.ImportConnectionsFromP4V(selectedPath);
        if (!result.Success)
        {
            IsStatusError = true;
            StatusMessage = result.ErrorMessage ?? "Failed to import connections.";
            return;
        }

        if (result.AddedCount == 0)
        {
            IsStatusError = true;
            StatusMessage = "Import completed, but all connections already existed.";
            return;
        }

        IsStatusError = false;
        StatusMessage = $"Imported {result.AddedCount} connection(s) from P4V.";

        if (result.Warnings.Count > 0)
        {
            string warningSummary = string.Join("\n", result.Warnings.Take(5));
            await _notificationService.NotifyWarning(
                result.Warnings.Count > 5
                    ? $"{warningSummary}\n...and {result.Warnings.Count - 5} more."
                    : warningSummary);
        }

        SelectedConnection = Connections.LastOrDefault();
        this.RaisePropertyChanged(nameof(ActiveConnection));
        this.RaisePropertyChanged(nameof(ActiveConnectionDisplay));
    }

}
