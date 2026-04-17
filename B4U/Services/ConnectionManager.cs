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

        AvailableConnections =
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

        ActiveConnection = AvailableConnections.First();
    }

    public ObservableCollection<ConnectionProfile> AvailableConnections { get; }

    [Reactive] private ConnectionProfile? _activeConnection;

    public void SetActiveConnection(ConnectionProfile profile)
    {
        ActiveConnection = profile;
        _userSettings.LastConnectionId = profile.Id;
        _appState.ActiveConnectionName = profile.DisplayName;
        _appState.ActiveWorkspace = profile.Workspace;
    }
}
