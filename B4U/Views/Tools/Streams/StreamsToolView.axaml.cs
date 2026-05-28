using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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

    private void OnStreamGraphNodeContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control sourceControl
            || sourceControl.DataContext is not StreamGraphNodeViewModel graphNode
            || ViewModel == null)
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
        flyout.ShowAt(sourceControl, true);
        e.Handled = true;
    }
}
