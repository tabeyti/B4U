using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Interactivity;
using B4U.ViewModels.Tools;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools;

public partial class WorkspacesToolView : ReactiveUserControl<WorkspacesToolViewModel>
{
    public WorkspacesToolView()
    {
        InitializeComponent();

        WorkspaceTreeDataGrid.RowPrepared += OnRowPrepared;
        WorkspaceTreeDataGrid.RowClearing += OnRowClearing;
    }

    private void OnRowPrepared(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.DoubleTapped += OnRowDoubleTapped;
    }

    private void OnRowClearing(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.DoubleTapped -= OnRowDoubleTapped;
    }

    private void OnRowDoubleTapped(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.OpenWorkspaceDetailsCommand != null)
        {
            ViewModel.OpenWorkspaceDetailsCommand.Execute();
        }
    }
}
