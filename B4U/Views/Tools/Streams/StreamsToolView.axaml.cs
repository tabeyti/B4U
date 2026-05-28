using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Streams;
using ReactiveUI.Avalonia;
using Splat;

namespace B4U.Views.Tools.Streams;

public partial class StreamsToolView : ReactiveUserControl<StreamsToolViewModel>
{
    public StreamsToolView()
    {
        InitializeComponent();
        StreamGraphEditor.AddHandler(
            InputElement.PointerReleasedEvent,
            OnStreamGraphNodePointerReleased,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);
    }

    private void OnFitGraphToScreenClick(object? sender, RoutedEventArgs e)
    {
        StreamGraphEditor.FitToScreen();
    }

    private void OnBringSelectedGraphNodeIntoViewClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedGraphNode == null)
        {
            return;
        }

        Point center = ViewModel.SelectedGraphNode.Location + new Vector(
            ViewModel.SelectedGraphNode.Width / 2d,
            StreamGraphNodeViewModel.NodeHeight / 2d);
        StreamGraphEditor.BringIntoView(center);
    }

    private void OnStreamGraphNodePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Right
            || ViewModel == null
            || e.Source is not Control sourceControl)
        {
            return;
        }

        Nodify.ItemContainer? itemContainer = sourceControl as Nodify.ItemContainer;
        if (itemContainer?.DataContext is not StreamGraphNodeViewModel graphNode)
        {
            return;
        }

        ShowStreamGraphNodeContextMenu(itemContainer, graphNode);
        e.Handled = true;
    }

    private void ShowStreamGraphNodeContextMenu(Control placementTarget, StreamGraphNodeViewModel graphNode)
    {
        if (ViewModel == null)
        {
            return;
        }

        ViewModel.SelectGraphNodeForContextMenu(graphNode);

        IStreamContextMenuService? service = Locator.Current.GetService<IStreamContextMenuService>();
        if (service == null)
        {
            return;
        }

        MenuFlyout flyout = service.BuildFor(ViewModel, [graphNode]);
        flyout.ShowAt(placementTarget, true);
    }
}
