using Avalonia.Controls;
using Avalonia.Interactivity;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Streams;
using ReactiveUI.Avalonia;
using Splat;
using B4U.Controls;

namespace B4U.Views.Tools.Streams;

public partial class StreamsToolView : ReactiveUserControl<StreamsToolViewModel>
{
    public StreamsToolView()
    {
        InitializeComponent();
    }

    private void OnFitGraphToScreenClick(object? sender, RoutedEventArgs e)
    {
        StreamMetroGraph.FitToScreen();
    }

    private void OnBringSelectedGraphNodeIntoViewClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedGraphNode == null)
        {
            return;
        }

        StreamMetroGraph.BringNodeIntoView(ViewModel.SelectedGraphNode);
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e)
    {
        StreamMetroGraph.ZoomIn();
    }

    private void OnZoomOutClick(object? sender, RoutedEventArgs e)
    {
        StreamMetroGraph.ZoomOut();
    }

    private void OnMetroGraphNodeContextRequested(object? sender, StreamMetroGraphNodeContextRequestedEventArgs e)
    {
        ShowStreamGraphNodeContextMenu(e.Node, e);
    }

    private void ShowStreamGraphNodeContextMenu(StreamGraphNodeViewModel graphNode, StreamMetroGraphNodeContextRequestedEventArgs args)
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

        args.Flyout = service.BuildFor(ViewModel, [graphNode]);
    }
}
