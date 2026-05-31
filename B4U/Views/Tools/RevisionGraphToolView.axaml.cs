using ReactiveUI.Avalonia;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using B4U.ViewModels.Tools;

namespace B4U.Views.Tools;

public partial class RevisionGraphToolView : ReactiveUserControl<RevisionGraphToolViewModel>
{
    public RevisionGraphToolView()
    {
        InitializeComponent();
        Editor.AddHandler(
            InputElement.PointerReleasedEvent,
            OnRevisionGraphNodePointerReleased,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);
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

    private void OnRevisionGraphNodePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Right
            || ViewModel == null
            || e.Source is not Control sourceControl)
        {
            return;
        }

        Nodify.ItemContainer? itemContainer = sourceControl as Nodify.ItemContainer;
        if (itemContainer?.DataContext is not RevisionGraphNodeViewModel graphNode)
        {
            return;
        }

        ShowNodeContextMenu(itemContainer, graphNode);
        e.Handled = true;
    }

    private void ShowNodeContextMenu(Control placementTarget, RevisionGraphNodeViewModel graphNode)
    {
        if (ViewModel == null)
        {
            return;
        }

        ViewModel.SelectedNode = graphNode;

        var flyout = new MenuFlyout
        {
            Items =
            {
                new MenuItem { Header = "Open Changelist", Command = ViewModel.OpenNodeChangelistCommand, CommandParameter = graphNode },
                new MenuItem { Header = "Show in History", Command = ViewModel.ShowInHistoryCommand },
                new MenuItem { Header = "Diff Previous", Command = ViewModel.DiffPreviousCommand },
                new MenuItem { Header = "Diff Selected", Command = ViewModel.DiffSelectedCommand },
                new MenuItem { Header = "Get Revision", Command = ViewModel.GetRevisionCommand },
                new MenuItem { Header = "Blame Revision", Command = ViewModel.BlameRevisionCommand },
                new MenuItem { Header = "Copy Revision Spec", Command = ViewModel.CopyRevisionSpecCommand }
            }
        };

        flyout.ShowAt(placementTarget, true);
    }
}
