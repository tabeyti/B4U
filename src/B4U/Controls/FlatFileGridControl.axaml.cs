using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Behaviors;
using B4U.ViewModels;

namespace B4U.Controls;

/// <summary>
/// Shared TreeDataGrid shell for flat file views with filtering, pagination, and common behaviors.
/// </summary>
public partial class FlatFileGridControl : UserControl
{
    /// <summary>
    /// Identifies the <see cref="DisplayFileNameOnly"/> direct property.
    /// </summary>
    public static readonly DirectProperty<FlatFileGridControl, bool> DisplayFileNameOnlyProperty =
        AvaloniaProperty.RegisterDirect<FlatFileGridControl, bool>(
            nameof(DisplayFileNameOnly),
            control => control.DisplayFileNameOnly);

    private TreeDataGridDragBehavior? _dragBehavior;
    private DropTargetBehavior? _dropTargetBehavior;
    private TreeDataGridSmoothScrollBehavior? _smoothScrollBehavior;
    private TreeDataGridFileContextMenuBehavior? _fileContextMenuBehavior;
    private INotifyPropertyChanged? _currentNotifier;
    private bool _displayFileNameOnly;
    private bool _behaviorSetupComplete;

    /// <summary>
    /// Initializes a new instance of the <see cref="FlatFileGridControl"/> class.
    /// </summary>
    public FlatFileGridControl()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        TreeDataGrid.DoubleTapped += OnTreeDataGridDoubleTapped;
        TreeDataGrid.KeyDown += OnTreeDataGridKeyDown;
        TreeDataGrid.RowPrepared += OnRowPrepared;
        TreeDataGrid.RowClearing += OnRowClearing;
    }

    /// <summary>
    /// Gets a value indicating whether path cells should render filenames only.
    /// </summary>
    public bool DisplayFileNameOnly
    {
        get => _displayFileNameOnly;
        private set => SetAndRaise(DisplayFileNameOnlyProperty, ref _displayFileNameOnly, value);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_currentNotifier != null)
        {
            _currentNotifier.PropertyChanged -= OnViewModelPropertyChanged;
            _currentNotifier = null;
        }

        if (DataContext is INotifyPropertyChanged notifier)
        {
            _currentNotifier = notifier;
            _currentNotifier.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateDisplayFileNameOnly();
        EnsureBehaviorsConfigured(DataContext as IFlatFileGridViewModel);
    }

    private void OnTreeDataGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not IFlatFileGridViewModel viewModel ||
            viewModel.RowDoubleTapCommand == null ||
            e.Source is not Control)
        {
            return;
        }

        if (viewModel.RowDoubleTapCommand.CanExecute(null))
        {
            viewModel.RowDoubleTapCommand.Execute(null);
        }
    }

    private void OnTreeDataGridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete ||
            e.KeyModifiers != KeyModifiers.None ||
            DataContext is not IFlatFileGridViewModel viewModel ||
            viewModel.DeleteSelectedItemsCommand == null)
        {
            return;
        }

        if (viewModel.DeleteSelectedItemsCommand.CanExecute(null))
        {
            viewModel.DeleteSelectedItemsCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnRowPrepared(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.PointerPressed += OnRowPointerPressed;
        UpdateReadRowClass(e.Row);
    }

    private void OnRowClearing(object? sender, TreeDataGridRowEventArgs e)
    {
        e.Row.PointerPressed -= OnRowPointerPressed;
        e.Row.Classes.Remove("review-file-read");
    }

    private void OnRowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not IFlatFileGridViewModel viewModel ||
            viewModel.RowAltClickCommand == null ||
            sender is not TreeDataGridRow row ||
            !e.KeyModifiers.HasFlag(KeyModifiers.Alt) ||
            !TreeDataGrid.TryGetRowModel<object>(row, out object? rowModel))
        {
            return;
        }

        if (viewModel.RowAltClickCommand.CanExecute(rowModel))
        {
            viewModel.RowAltClickCommand.Execute(rowModel);
            e.Handled = true;
        }
    }

    private void UpdateReadRowClass(TreeDataGridRow row)
    {
        if (TreeDataGrid.TryGetRowModel<object>(row, out object? rowModel) &&
            rowModel is IFlatFileGridReadState { IsRead: true })
        {
            if (!row.Classes.Contains("review-file-read"))
            {
                row.Classes.Add("review-file-read");
            }
            return;
        }

        row.Classes.Remove("review-file-read");
    }

    private void EnsureBehaviorsConfigured(IFlatFileGridViewModel? viewModel)
    {
        if (_behaviorSetupComplete || viewModel == null)
        {
            return;
        }

        BehaviorCollection behaviors = Interaction.GetBehaviors(TreeDataGrid);

        if (viewModel.EnableSmoothScroll)
        {
            _smoothScrollBehavior = new TreeDataGridSmoothScrollBehavior();
            behaviors.Add(_smoothScrollBehavior);
        }

        if (viewModel.EnableFileContextMenu)
        {
            _fileContextMenuBehavior = new TreeDataGridFileContextMenuBehavior();
            behaviors.Add(_fileContextMenuBehavior);
        }

        if (viewModel?.EnableDragDrop == true)
        {
            _dragBehavior = new TreeDataGridDragBehavior
            {
                ControlId = viewModel.DragDropControlId
            };
            behaviors.Add(_dragBehavior);
        }

        if (viewModel?.EnableDropTarget == true)
        {
            _dropTargetBehavior = new DropTargetBehavior
            {
                AcceptedTypes = viewModel.DropTargetAcceptedTypes,
                ShowDropZoneIndicator = true,
                DropZoneOpacity = 0.1
            };
            behaviors.Add(_dropTargetBehavior);
        }

        behaviors.Add(new TreeDataGridDoubleTapDiffBehavior());

        _behaviorSetupComplete = true;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(IFlatFileGridViewModel.ShowFileNameOnly))
        {
            UpdateDisplayFileNameOnly();
        }
    }

    private void UpdateDisplayFileNameOnly()
    {
        DisplayFileNameOnly = (DataContext as IFlatFileGridViewModel)?.ShowFileNameOnly ?? false;
    }
}
