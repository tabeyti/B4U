using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace B4U.LaneGrapher.LaneGraph;

public sealed class LaneNodeContextRequestedEventArgs : RoutedEventArgs
{
    public LaneNodeContextRequestedEventArgs(RoutedEvent routedEvent, LaneNode node, ContextRequestedEventArgs contextArgs)
        : base(routedEvent)
    {
        Node = node;
        ContextArgs = contextArgs;
    }

    public LaneNode Node { get; }

    public ContextRequestedEventArgs ContextArgs { get; }

    public ContextMenu? ContextMenu { get; set; }
}
