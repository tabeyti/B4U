using Avalonia.Interactivity;
using Avalonia.Input;

namespace B4U.LaneGrapher.LaneGraph;

public sealed class LaneNodePointerReleasedEventArgs : RoutedEventArgs
{
    public LaneNodePointerReleasedEventArgs(RoutedEvent routedEvent, LaneNode node, PointerReleasedEventArgs pointerArgs)
        : base(routedEvent)
    {
        Node = node;
        PointerArgs = pointerArgs;
    }

    public LaneNode Node { get; }

    public PointerReleasedEventArgs PointerArgs { get; }
}
