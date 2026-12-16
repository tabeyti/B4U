using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using B4U.Controls;
using B4U.Models.LaneGraph;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using ReactiveUI.Avalonia;
using Serilog;
using Splat;

namespace B4U.Views.Tools;

public partial class RevisionGraphToolView : ReactiveUserControl<RevisionGraphToolViewModel>
{
    private static readonly GridLength HiddenColumnWidth = new(0d);
    private static readonly GridLength SplitterColumnWidth = new(1d);
    private readonly Serilog.ILogger _logger = Log.ForContext<RevisionGraphToolView>();
    private GridLength _revisionListColumnVisibleWidth = new(320d);
    private GridLength _detailsColumnVisibleWidth = new(360d);
    private RevisionGraphToolViewModel? _subscribedViewModel;
    private Stopwatch? _pendingLaneGraphLayoutWatch;
    private int _pendingLaneGraphLayoutNodes;
    private int _pendingLaneGraphLayoutEdges;
    private int _pendingLaneGraphLayoutLanes;
    private bool _pendingSelectedNodeScroll;

    public RevisionGraphToolView()
    {
        InitializeComponent();
        RevisionLaneGraph.LayoutUpdated += OnRevisionLaneGraphLayoutUpdated;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        base.OnDataContextChanged(e);

        _subscribedViewModel = ViewModel;
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdatePanelColumnVisibility();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        if (e.PropertyName == nameof(RevisionGraphToolViewModel.LaneGraphModel))
        {
            LaneGraphModel model = ViewModel.LaneGraphModel;
            _pendingLaneGraphLayoutWatch = Stopwatch.StartNew();
            _pendingLaneGraphLayoutNodes = model.Nodes.Count;
            _pendingLaneGraphLayoutEdges = model.Edges.Count;
            _pendingLaneGraphLayoutLanes = model.Lanes.Count;
            _logger.Information(
                "RevisionGraphPerf ViewModelAssigned LaneGraph Lanes={LaneCount} Nodes={NodeCount} Edges={EdgeCount}",
                _pendingLaneGraphLayoutLanes,
                _pendingLaneGraphLayoutNodes,
                _pendingLaneGraphLayoutEdges);
            QueueSelectedNodeScroll();
            return;
        }

        if (e.PropertyName == nameof(RevisionGraphToolViewModel.SelectedLaneNode))
        {
            QueueSelectedNodeScroll();
            return;
        }

        if (e.PropertyName == nameof(RevisionGraphToolViewModel.ShowRevisionListPanel)
            || e.PropertyName == nameof(RevisionGraphToolViewModel.ShowRevisionDetailsPanel))
        {
            UpdatePanelColumnVisibility();
        }
    }

    private void UpdatePanelColumnVisibility()
    {
        bool showRevisionList = ViewModel?.ShowRevisionListPanel ?? true;
        bool showDetails = ViewModel?.ShowRevisionDetailsPanel ?? true;

        if (showRevisionList)
        {
            MainLayoutGrid.ColumnDefinitions[0].Width = _revisionListColumnVisibleWidth;
            MainLayoutGrid.ColumnDefinitions[1].Width = SplitterColumnWidth;
        }
        else
        {
            if (MainLayoutGrid.ColumnDefinitions[0].Width.Value > 0d)
            {
                _revisionListColumnVisibleWidth = MainLayoutGrid.ColumnDefinitions[0].Width;
            }

            MainLayoutGrid.ColumnDefinitions[0].Width = HiddenColumnWidth;
            MainLayoutGrid.ColumnDefinitions[1].Width = HiddenColumnWidth;
        }

        if (showDetails)
        {
            MainLayoutGrid.ColumnDefinitions[4].Width = _detailsColumnVisibleWidth;
            MainLayoutGrid.ColumnDefinitions[3].Width = SplitterColumnWidth;
        }
        else
        {
            if (MainLayoutGrid.ColumnDefinitions[4].Width.Value > 0d)
            {
                _detailsColumnVisibleWidth = MainLayoutGrid.ColumnDefinitions[4].Width;
            }

            MainLayoutGrid.ColumnDefinitions[4].Width = HiddenColumnWidth;
            MainLayoutGrid.ColumnDefinitions[3].Width = HiddenColumnWidth;
        }
    }

    private void OnRevisionLaneGraphLayoutUpdated(object? sender, EventArgs e)
    {
        if (_pendingLaneGraphLayoutWatch is null)
        {
            return;
        }

        _pendingLaneGraphLayoutWatch.Stop();
        _logger.Information(
            "RevisionGraphPerf LaneGraphLayoutUpdated Lanes={LaneCount} Nodes={NodeCount} Edges={EdgeCount} ElapsedSinceModelAssignedMs={ElapsedMs:F1}",
            _pendingLaneGraphLayoutLanes,
            _pendingLaneGraphLayoutNodes,
            _pendingLaneGraphLayoutEdges,
            _pendingLaneGraphLayoutWatch.Elapsed.TotalMilliseconds);
        _pendingLaneGraphLayoutWatch = null;
        TryBringSelectedLaneNodeIntoView();
    }

    private void OnBringSelectedIntoViewClick(object? sender, RoutedEventArgs e)
    {
        QueueSelectedNodeScroll();
    }

    private void QueueSelectedNodeScroll()
    {
        _pendingSelectedNodeScroll = true;
        Dispatcher.UIThread.Post(TryBringSelectedLaneNodeIntoView, DispatcherPriority.Loaded);
    }

    private void TryBringSelectedLaneNodeIntoView()
    {
        if (!_pendingSelectedNodeScroll || ViewModel?.SelectedLaneNode is not { } selectedLaneNode)
        {
            return;
        }

        RevisionLaneGraph.BringNodeIntoView(selectedLaneNode);
        _pendingSelectedNodeScroll = false;
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e)
    {
        RevisionLaneGraph.ZoomIn();
    }

    private void OnZoomOutClick(object? sender, RoutedEventArgs e)
    {
        RevisionLaneGraph.ZoomOut();
    }

    private void OnLaneGraphNodePointerReleased(object? sender, RevisionLaneGraphNodePointerReleasedEventArgs e)
    {
        if (ViewModel == null
            || e.Node.Content is not RevisionGraphNodeContent content)
        {
            return;
        }

        ViewModel.SelectedNode = content.Node;
    }

    private void OnLaneGraphNodeContextRequested(object? sender, RevisionLaneGraphNodeContextRequestedEventArgs e)
    {
        if (ViewModel == null
            || e.Node.Content is not RevisionGraphNodeContent content)
        {
            return;
        }

        ViewModel.SelectedNode = content.Node;
        IChangelistContextMenuService? service = Locator.Current.GetService<IChangelistContextMenuService>();
        if (service is not null)
        {
            e.MenuFlyout = service.BuildFor(ViewModel, [content.Node]);
        }
    }

    private void OnLaneGraphColumnHeaderContextRequested(object? sender, RevisionLaneGraphColumnHeaderContextRequestedEventArgs e)
    {
        if (ViewModel == null
            || e.Header.Label is null
            || !long.TryParse(e.Header.Label.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long change)
            || change <= 0)
        {
            return;
        }

        IChangelistContextMenuService? service = Locator.Current.GetService<IChangelistContextMenuService>();
        if (service is not null)
        {
            e.MenuFlyout = service.BuildFor(ViewModel, [change]);
        }
    }
}
