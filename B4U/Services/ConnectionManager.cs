using System.Collections.ObjectModel;
using System.Linq;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using B4U.Configuration;
using B4U.Models;
using B4U.State;

namespace B4U.Services;

internal sealed partial class ConnectionManager : ReactiveObject
{
    private readonly AppState _appState;
    private readonly UserSettings _userSettings;

    public ConnectionManager(AppState appState, UserSettings userSettings)
    {
        _appState = appState;
        _userSettings = userSettings;

        IReadOnlyList<ConnectionProfile> persistedConnections = _userSettings.Connections.Count > 0
            ? _userSettings.Connections
            : CreateDefaultConnections();

        AvailableConnections = new ObservableCollection<ConnectionProfile>(
            persistedConnections.Select(connection => new ConnectionProfile
            {
                Id = connection.Id,
                DisplayName = connection.DisplayName,
                Port = connection.Port,
                Workspace = connection.Workspace
            }));

        ActiveConnection = AvailableConnections.FirstOrDefault(connection => connection.Id == _userSettings.LastConnectionId)
            ?? AvailableConnections.First();
        UpdateActiveConnectionFlags();
        SyncSharedState();
        SaveConnections();
    }

    public ObservableCollection<ConnectionProfile> AvailableConnections { get; }

    [Reactive] private ConnectionProfile? _activeConnection;

    public void SetActiveConnection(ConnectionProfile profile)
    {
        if (!AvailableConnections.Contains(profile))
        {
            return;
        }

        ActiveConnection = profile;
        _userSettings.LastConnectionId = profile.Id;
        UpdateActiveConnectionFlags();
        SyncSharedState();
        SaveConnections();
    }

    public void AddConnection(ConnectionProfile profile)
    {
        if (AvailableConnections.Any(existing => existing.Id == profile.Id))
        {
            return;
        }

        AvailableConnections.Add(profile);
        if (ActiveConnection is null)
        {
            ActiveConnection = profile;
            _userSettings.LastConnectionId = profile.Id;
        }

        UpdateActiveConnectionFlags();
        SyncSharedState();
        SaveConnections();
    }

    public void RemoveConnection(string connectionId)
    {
        ConnectionProfile? profile = AvailableConnections.FirstOrDefault(connection => connection.Id == connectionId);
        if (profile is null)
        {
            return;
        }

        bool removedActiveConnection = ReferenceEquals(profile, ActiveConnection);
        AvailableConnections.Remove(profile);

        if (removedActiveConnection)
        {
            ActiveConnection = AvailableConnections.FirstOrDefault();
            _userSettings.LastConnectionId = ActiveConnection?.Id ?? string.Empty;
        }

        UpdateActiveConnectionFlags();
        SyncSharedState();
        SaveConnections();
    }

    private void SyncSharedState()
    {
        if (ActiveConnection is null)
        {
            _appState.ActiveConnectionId = string.Empty;
            _appState.ActiveConnectionName = string.Empty;
            _appState.ActiveWorkspace = string.Empty;
            return;
        }

        _appState.ActiveConnectionId = ActiveConnection.Id;
        _appState.ActiveConnectionName = ActiveConnection.DisplayName;
        _appState.ActiveWorkspace = ActiveConnection.Workspace;
    }

    private void UpdateActiveConnectionFlags()
    {
        string? activeId = ActiveConnection?.Id;
        foreach (ConnectionProfile connection in AvailableConnections)
        {
            connection.IsActive = connection.Id == activeId;
        }
    }

    private void SaveConnections()
    {
        _userSettings.Connections =
        [
            .. AvailableConnections.Select(connection => new ConnectionProfile
            {
                Id = connection.Id,
                DisplayName = connection.DisplayName,
                Port = connection.Port,
                Workspace = connection.Workspace,
                IsActive = connection.IsActive
            })
        ];
        _userSettings.Save();
    }

    private static IReadOnlyList<ConnectionProfile> CreateDefaultConnections()
    {
        return
        [
            new ConnectionProfile
            {
                Id = "main",
                DisplayName = "Main Depot",
                Port = "ssl:perforce.example.com:1666",
                Workspace = "b4u-main-ws"
            },
            new ConnectionProfile
            {
                Id = "sandbox",
                DisplayName = "Sandbox Depot",
                Port = "ssl:perforce-sandbox.example.com:1666",
                Workspace = "b4u-sandbox-ws"
            }
        ];
    }
}
