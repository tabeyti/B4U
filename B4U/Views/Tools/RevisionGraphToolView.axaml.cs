using System;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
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
        if (e.PropertyName != nameof(RevisionGraphToolViewModel.LaneGraphModel) || ViewModel is null)
        {
            return;
        }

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
                new MenuItem { Header = "Diff Previous", Command = ViewModel.DiffPreviousCommand },
                new MenuItem { Header = "Diff Selected", Command = ViewModel.DiffSelectedCommand },
                new MenuItem { Header = "Get Revision", Command = ViewModel.GetRevisionCommand },
                new MenuItem { Header = "Blame Revision", Command = ViewModel.BlameRevisionCommand },
                new MenuItem { Header = "Copy Revision Spec", Command = ViewModel.CopyRevisionSpecCommand }
            }
        };
    }
}
