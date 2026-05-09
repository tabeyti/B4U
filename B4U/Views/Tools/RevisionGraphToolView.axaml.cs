using ReactiveUI.Avalonia;
using Avalonia;
using Avalonia.Interactivity;
using B4U.ViewModels.Tools;

namespace B4U.Views.Tools;

public partial class RevisionGraphToolView : ReactiveUserControl<RevisionGraphToolViewModel>
{
    public RevisionGraphToolView()
    {
        InitializeComponent();
    }

    private void OnFitToScreenClick(object? sender, RoutedEventArgs e)
    {
        Editor.FitToScreen();
    }

    private void OnBringSelectedIntoViewClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedNode == null)
        {
            return;
        }

        Point center = ViewModel.SelectedNode.Location + new Vector(
            RevisionGraphNodeViewModel.NodeWidth / 2d,
            RevisionGraphNodeViewModel.NodeHeight / 2d);
        Editor.BringIntoView(center);
    }
}
