using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using ReactiveUI.Avalonia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using System;
using System.Linq;
using System.Reactive.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ReactiveUI;

namespace B4U.Views.Tools;

public partial class NavToolView : ReactiveUserControl<NavToolViewModel>
{
    private bool _isDepotRowSelectionHooked;
    private bool _isWorkspaceRowSelectionHooked;

    public NavToolView()
    {
        InitializeComponent();

        DepotTreeDataGrid.RowPrepared += OnRowPrepared;
        DepotTreeDataGrid.RowClearing += OnRowClearing;
        DepotTreeDataGrid.Loaded += (_, _) => HookRowSelectionsIfAvailable();
        WorkspaceTreeDataGrid.Loaded += (_, _) => HookRowSelectionsIfAvailable();

        this.WhenActivated(disposables =>
        {
            disposables(this.WhenAnyValue(view => view.ViewModel)
                .WhereNotNull()
                .SelectMany(viewModel => viewModel.WhenAnyValue(vm => vm.SelectedNavMode))
                .Subscribe(async mode =>
                {
                    await Dispatcher.UIThread.InvokeAsync(async () =>
                    {
                        if (mode == NavViewMode.Workspace)
                        {
                            await ScrollSelectionIntoViewAsync(WorkspaceTreeDataGrid, ViewModel?.WorkspaceItemsSource);
                        }
                        else
                        {
                            await ScrollSelectionIntoViewAsync(DepotTreeDataGrid, ViewModel?.ItemsSource);
                        }
                    }, DispatcherPriority.Background);
                }));
        });
    }

    private void HookRowSelectionsIfAvailable()
    {
        if (!_isDepotRowSelectionHooked && DepotTreeDataGrid.RowSelection != null)
        {
            DepotTreeDataGrid.RowSelection.SelectionChanged += OnDepotRowSelectionChanged;
            _isDepotRowSelectionHooked = true;
        }

        if (!_isWorkspaceRowSelectionHooked && WorkspaceTreeDataGrid.RowSelection != null)
        {
            WorkspaceTreeDataGrid.RowSelection.SelectionChanged += OnWorkspaceRowSelectionChanged;
            _isWorkspaceRowSelectionHooked = true;
        }
    }

    private async void OnDepotRowSelectionChanged(object? sender, EventArgs e)
    {
        await ScrollSelectionIntoViewAsync(DepotTreeDataGrid, ViewModel?.ItemsSource);
    }

    private async void OnWorkspaceRowSelectionChanged(object? sender, EventArgs e)
    {
        await ScrollSelectionIntoViewAsync(WorkspaceTreeDataGrid, ViewModel?.WorkspaceItemsSource);
    }

    private async Task ScrollSelectionIntoViewAsync<TModel>(
        TreeDataGrid treeDataGrid,
        ITreeDataGridSource<TModel>? itemsSource)
    {
        if (itemsSource == null)
        {
            return;
        }

        var rowSelection = treeDataGrid.RowSelection;
        if (rowSelection == null)
        {
            return;
        }

        var selectedModelIndex = rowSelection.SelectedIndex;
        if (selectedModelIndex == default)
        {
            return;
        }

        int rowIndex = itemsSource.Rows.ModelIndexToRowIndex(selectedModelIndex);
        if (rowIndex < 0)
        {
            return;
        }

        if (treeDataGrid.TryGetRow(rowIndex) is { } realizedRow)
        {
            realizedRow.BringIntoView();
            return;
        }

        double estimatedRowHeight = GetEstimatedRowHeight(treeDataGrid);
        if (estimatedRowHeight <= 0)
        {
            estimatedRowHeight = 24;
        }

        TryScrollToRow(treeDataGrid, rowIndex, estimatedRowHeight);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (treeDataGrid.TryGetRow(rowIndex) is { } row)
            {
                row.BringIntoView();
            }
        }, DispatcherPriority.Background);
    }

    private static void TryScrollToRow(TreeDataGrid treeDataGrid, int rowIndex, double estimatedRowHeight)
    {
        object? scrollViewer = treeDataGrid.GetType().GetProperty("Scroll", BindingFlags.Public | BindingFlags.Instance)
            ?.GetValue(treeDataGrid);

        if (scrollViewer == null)
        {
            return;
        }

        PropertyInfo? offsetProperty = scrollViewer.GetType().GetProperty("Offset", BindingFlags.Public | BindingFlags.Instance);
        if (offsetProperty == null || !offsetProperty.CanWrite)
        {
            return;
        }

        object? offsetValue = offsetProperty.GetValue(scrollViewer);
        if (offsetValue is not Vector currentOffset)
        {
            return;
        }

        offsetProperty.SetValue(scrollViewer, currentOffset.WithY(rowIndex * estimatedRowHeight));
    }

    private static double GetEstimatedRowHeight(TreeDataGrid treeDataGrid)
    {
        TreeDataGridRow? realizedRow = treeDataGrid.GetVisualDescendants()
            .OfType<TreeDataGridRow>()
            .FirstOrDefault(r => r.Bounds.Height > 0);

        return realizedRow?.Bounds.Height ?? 0;
    }

    void OnRowPrepared(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.DoubleTapped += Row_DoubleTapped;
    }

    void OnRowClearing(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.DoubleTapped -= Row_DoubleTapped;
    }

    void Row_DoubleTapped(object? sender, RoutedEventArgs e)
    {
        var row = (TreeDataGridRow)sender!;

        if (DepotTreeDataGrid.TryGetRowModel<NavTreeItemViewModel>(row, out var vm))
        {
            if (vm is not null)
            {
                if (vm.IsDirectory)
                {
                    vm.IsExpanded = !vm.IsExpanded;

                    var indexPath = ViewModel!.GetIndexPathForItem(vm);
                    if (indexPath != null)
                    {
                        if (vm.IsExpanded) ViewModel.ItemsSource.Expand(indexPath.Value);
                        else ViewModel.ItemsSource.Collapse(indexPath.Value);
                    }
                }
                else
                {
                    ViewModel!.AppState.ActiveOpenInEditorFileRecord = vm.FstatRecord;
                }
            }
        }
    }
}
