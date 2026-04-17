using System.Reactive.Linq;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;

namespace B4U.ViewModels;

internal sealed partial class HeaderStatusViewModel : ViewModelBase
{
    public HeaderStatusViewModel(AppState appState, ConnectionManager connectionManager, INotificationService notificationService)
    {
        this.WhenAnyValue(_ => appState.ActiveConnectionName)
            .Subscribe(value => ActiveConnectionName = string.IsNullOrWhiteSpace(value) ? "No active connection" : value);
        this.WhenAnyValue(_ => appState.ActiveWorkspace)
            .Subscribe(value => ActiveWorkspace = string.IsNullOrWhiteSpace(value) ? "Workspace not selected" : value);
        this.WhenAnyValue(_ => notificationService.LastMessage)
            .Subscribe(value => StatusMessage = string.IsNullOrWhiteSpace(value) ? "Application shell initialized" : value);

        if (connectionManager.ActiveConnection is { } activeConnection)
        {
            appState.ActiveConnectionName = activeConnection.DisplayName;
            appState.ActiveWorkspace = activeConnection.Workspace;
        }
    }

    [Reactive] private string _activeConnectionName = "No active connection";

    [Reactive] private string _activeWorkspace = "Workspace not selected";

    [Reactive] private string _statusMessage = "Application initialized";
}
