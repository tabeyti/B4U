using System;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using B4U.ViewModels.Tools;
using ReactiveUI.Avalonia;
using Serilog;
using B4U.LaneGrapher.LaneGraph;

namespace B4U.Views.Tools;

public partial class RevisionGraphToolView : ReactiveUserControl<RevisionGraphToolViewModel>
{
    private readonly ILogger _logger = Log.ForContext<RevisionGraphToolView>();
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
        RevisionLaneGraph.ReloadDiagnostics += OnRevisionLaneGraphReloadDiagnostics;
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

    private void OnRevisionLaneGraphReloadDiagnostics(object? sender, LaneGraphReloadDiagnosticsEventArgs e)
    {
        _logger.Information(
            "RevisionGraphPerf LaneGraphReloadComplete Lanes={LaneCount} VisibleLanes={VisibleLaneCount} Nodes={NodeCount} Edges={EdgeCount} Columns={ColumnCount} HeaderVisuals={HeaderVisualCount} LaneBackgroundVisuals={LaneBackgroundVisualCount} LaneGutterVisuals={LaneGutterVisualCount} NodeCanvasVisuals={NodeCanvasVisualCount} NodePresenters={NodePresenterCount} EdgePaths={EdgePathCount} ClearMs={ClearMs:F1} LaneIndexMs={LaneIndexMs:F1} HeaderMs={HeaderMs:F1} BackgroundMs={BackgroundMs:F1} GutterMs={GutterMs:F1} EdgeMs={EdgeMs:F1} NodeMs={NodeMs:F1} TotalMs={TotalMs:F1}",
            e.ModelLaneCount,
            e.VisibleLaneCount,
            e.ModelNodeCount,
            e.ModelEdgeCount,
            e.ColumnCount,
            e.HeaderVisualCount,
            e.LaneBackgroundVisualCount,
            e.LaneGutterVisualCount,
            e.NodeCanvasVisualCount,
            e.NodePresenterCount,
            e.EdgePathCount,
            e.ClearMilliseconds,
            e.LaneIndexMilliseconds,
            e.HeaderMilliseconds,
            e.BackgroundMilliseconds,
            e.GutterMilliseconds,
            e.EdgeMilliseconds,
            e.NodeMilliseconds,
            e.TotalMilliseconds);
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

    private void OnLaneGraphNodePointerReleased(object? sender, LaneNodePointerReleasedEventArgs e)
    {
        if (ViewModel == null
            || e.Node.Content is not RevisionGraphNodeContent content)
        {
            return;
        }

        ViewModel.SelectedNode = content.Node;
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
                new Separator(),
                new MenuItem { Header = "Diff Previous", Command = ViewModel.DiffPreviousCommand },
                new MenuItem { Header = "Diff Selected", Command = ViewModel.DiffSelectedCommand },
                new Separator(),
                new MenuItem { Header = "Get Revision", Command = ViewModel.GetRevisionCommand },
                new MenuItem { Header = "Blame Revision", Command = ViewModel.BlameRevisionCommand },
                new Separator(),
                new MenuItem { Header = "Copy Revision Spec", Command = ViewModel.CopyRevisionSpecCommand }
            }
        };
    }
}
