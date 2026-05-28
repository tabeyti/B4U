using Avalonia;
using Avalonia.Interactivity;
using B4U.ViewModels.Tools.Streams;
using ReactiveUI.Avalonia;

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
}
