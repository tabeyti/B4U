using Avalonia.Controls;
using Avalonia.Interactivity;
using B4U.ViewModels.Tools;
using ReactiveUI.Avalonia;
using XieJiang.Gantt.Avalonia.LaneGraph;

namespace B4U.Views.Tools;

public partial class RevisionGraphToolView : ReactiveUserControl<RevisionGraphToolViewModel>
{
    public RevisionGraphToolView()
    {
        InitializeComponent();
    }

    private void OnBringSelectedIntoViewClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedLaneNode != null)
        {
            RevisionLaneGraph.BringNodeIntoView(ViewModel.SelectedLaneNode);
        }
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e)
    {
        RevisionLaneGraph.ZoomIn();
    }

    private void OnZoomOutClick(object? sender, RoutedEventArgs e)
    {
        RevisionLaneGraph.ZoomOut();
    }

    private void OnLaneGraphNodeContextRequested(object? sender, LaneNodeContextRequestedEventArgs e)
    {
        if (ViewModel == null
            || e.Node.Content is not RevisionGraphNodeContent content)
        {
            return;
        }

        ViewModel.SelectedNode = content.Node;
        e.ContextMenu = new ContextMenu
        {
            Items =
            {
                new MenuItem { Header = "Open Changelist", Command = ViewModel.OpenNodeChangelistCommand, CommandParameter = content.Node },
                new MenuItem { Header = "Show in History", Command = ViewModel.ShowInHistoryCommand },
                new MenuItem { Header = "Diff Previous", Command = ViewModel.DiffPreviousCommand },
                new MenuItem { Header = "Diff Selected", Command = ViewModel.DiffSelectedCommand },
                new MenuItem { Header = "Get Revision", Command = ViewModel.GetRevisionCommand },
                new MenuItem { Header = "Blame Revision", Command = ViewModel.BlameRevisionCommand },
                new MenuItem { Header = "Copy Revision Spec", Command = ViewModel.CopyRevisionSpecCommand }
            }
        };
    }
}
