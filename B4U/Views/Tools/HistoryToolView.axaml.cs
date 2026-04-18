using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Interactivity;
using ReactiveUI.Avalonia;
using B4U.ViewModels.Tools;

namespace B4U.Views.Tools;

public partial class HistoryToolView : ReactiveUserControl<HistoryToolViewModel>
{
    public HistoryToolView()
    {
        InitializeComponent();

        HistoryTreeDataGrid.RowPrepared += OnRowPrepared;
        HistoryTreeDataGrid.RowClearing += OnRowClearing;
        FileHistoryTreeDataGrid.RowPrepared += OnFileHistoryRowPrepared;
        FileHistoryTreeDataGrid.RowClearing += OnFileHistoryRowClearing;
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
        if (ViewModel?.OpenSubmittedChangesCommand != null)
        {
            ViewModel.OpenSubmittedChangesCommand.Execute();
        }
    }

    private void OnFileHistoryRowPrepared(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.DoubleTapped += OnFileHistoryRowDoubleTapped;
    }

    private void OnFileHistoryRowClearing(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.DoubleTapped -= OnFileHistoryRowDoubleTapped;
    }

    private void OnFileHistoryRowDoubleTapped(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.DiffAgainstPreviousCommand != null)
        {
            ViewModel.DiffAgainstPreviousCommand.Execute();
        }
    }
}
