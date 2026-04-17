using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.State;

internal sealed partial class AppState : ReactiveObject
{
    [Reactive] private string _activeConnectionName = string.Empty;

    [Reactive] private string _activeWorkspace = string.Empty;
}
