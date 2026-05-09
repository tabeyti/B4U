using Avalonia;
using B4U.ViewModels;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

public enum RevisionGraphConnectorFlow
{
    Input,
    Output
}

public sealed partial class RevisionGraphConnectorViewModel : ViewModelBase
{
    public RevisionGraphConnectorViewModel(RevisionGraphNodeViewModel node, RevisionGraphConnectorFlow flow)
    {
        Node = node;
        Flow = flow;
    }

    public RevisionGraphNodeViewModel Node { get; }
    public RevisionGraphConnectorFlow Flow { get; }

    [Reactive] private Point _anchor;
    [Reactive] private bool _isConnected;
}
