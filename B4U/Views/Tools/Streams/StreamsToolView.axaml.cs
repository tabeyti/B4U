using Avalonia.Controls;
using Avalonia.Interactivity;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Streams;
using ReactiveUI.Avalonia;
using Splat;
using System.Linq;
using B4U.LaneGrapher.LaneGraph;

namespace B4U.Views.Tools.Streams;

public partial class StreamsToolView : ReactiveUserControl<StreamsToolViewModel>
{
    public StreamsToolView()
    {
        InitializeComponent();
    }

    private void OnFitGraphToScreenClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedLaneNode != null)
        {
            StreamLaneGraph.BringNodeIntoView(ViewModel.SelectedLaneNode);
        }
    }

    private void OnBringSelectedGraphNodeIntoViewClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedGraphNode == null)
        {
            return;
        }

        if (ViewModel.SelectedLaneNode != null)
        {
            StreamLaneGraph.BringNodeIntoView(ViewModel.SelectedLaneNode);
        }
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e)
    {
        StreamLaneGraph.ZoomIn();
    }

    private void OnZoomOutClick(object? sender, RoutedEventArgs e)
    {
        StreamLaneGraph.ZoomOut();
    }

    private void OnLaneGraphNodeContextRequested(object? sender, LaneNodeContextRequestedEventArgs e)
    {
        if (e.Node.Content is not StreamLaneGraphNodeContent content)
        {
            return;
        }

        ShowStreamGraphNodeContextMenu(content.Node, e);
    }

    private void ShowStreamGraphNodeContextMenu(StreamGraphNodeViewModel graphNode, LaneNodeContextRequestedEventArgs args)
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
        var contextMenu = new ContextMenu();
        foreach (object? item in flyout.Items.ToList())
        {
            contextMenu.Items.Add(item);
        }

        args.ContextMenu = contextMenu;
    }
}
