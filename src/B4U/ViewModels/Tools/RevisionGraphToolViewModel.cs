using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using B4U.Common;
using B4U.Models.RevisionGraph;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using Avalonia.Media;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Models.LaneGraph;

namespace B4U.ViewModels.Tools;

public partial class RevisionGraphToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly IRevisionGraphService _revisionGraphService;
    private readonly IRevisionGraphLayoutService _revisionGraphLayoutService;
    private readonly AppState _appState;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly ISyncWorkflowService _syncWorkflowService;
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;

    private FStatRecord? _pendingFileRecord;
    private IReadOnlyDictionary<RevisionGraphNodeViewModel, IReadOnlyList<RevisionGraphEdgeViewModel>> _edgesByNode =
        new Dictionary<RevisionGraphNodeViewModel, IReadOnlyList<RevisionGraphEdgeViewModel>>();
    private Dictionary<RevisionGraphNodeViewModel, LaneNode> _laneNodesByNode = [];
    private bool _lastProjectionUsedRelatedOnly;
    private bool _isApplyingGraph;
    private int _loadVersion;

    [Reactive] private string _currentPath = string.Empty;
    [Reactive] private string _statusText = "Select a file and open Revision Graph.";
    [Reactive] private int _maxRevisions = 200;
    [Reactive] private RevisionGraphNodeViewModel? _selectedNode;
    [Reactive] private RevisionGraphEdgeViewModel? _selectedRelationship;
    [Reactive] private string _resultTotals = "0 nodes";
    [Reactive] private RevisionGraphHistoryMode _historyMode = RevisionGraphHistoryMode.FollowBranches;
    [Reactive] private RevisionGraphDirection _direction = RevisionGraphDirection.AncestorsAndDescendants;
    [Reactive] private string _includePathFilterText = string.Empty;
    [Reactive] private string _excludePathFilterText = string.Empty;
    [Reactive] private string _queryCostText = "Linear mode: low cost.";
    [Reactive] private bool _showOnlyRelatedToSelection;
    [Reactive] private bool _showIntegrationLabels = true;
    [Reactive] private bool _showDebugOverlay;
    [Reactive] private bool _useCurvedGraphEdges = true;
    [Reactive] private bool _showRevisionListPanel = true;
    [Reactive] private bool _showRevisionDetailsPanel = true;
    [Reactive] private double _revisionGraphNodeGap = 12d;
    [Reactive] private DateModes _laneGraphDateMode = DateModes.Weekly;
    [Reactive] private LaneGraphModel _laneGraphModel = new();
    [Reactive] private LaneNode? _selectedLaneNode;

    [Reactive] private IReadOnlyList<RevisionGraphNodeViewModel> _nodes = [];
    [Reactive] private IReadOnlyList<RevisionGraphEdgeViewModel> _edges = [];

    public ObservableCollection<RevisionGraphEdgeViewModel> SelectedRelationships { get; } = [];
    public ObservableCollection<RevisionGraphLaneFilterItemViewModel> LaneFilters { get; } = [];
    public IReadOnlyList<RevisionGraphHistoryMode> HistoryModeOptions { get; } =
    [
        RevisionGraphHistoryMode.FollowBranches,
        RevisionGraphHistoryMode.Linear,
        RevisionGraphHistoryMode.ContentHistory
    ];
    public IReadOnlyList<RevisionGraphDirection> DirectionOptions { get; } =
    [
        RevisionGraphDirection.AncestorsAndDescendants,
        RevisionGraphDirection.AncestorsOnly,
        RevisionGraphDirection.DescendantsOnly
    ];
    public IReadOnlyList<DateModes> LaneGraphDateModeOptions { get; } =
    [
        DateModes.Weekly,
        DateModes.Monthly,
        DateModes.Seasonally,
        DateModes.Yearly
    ];
    public RevisionGraph? Graph { get; private set; }

    public RevisionGraphToolViewModel(
        ILogger logger,
        IRevisionGraphService revisionGraphService,
        IRevisionGraphLayoutService revisionGraphLayoutService,
        AppState appState,
        IToolNavigationService toolNavigationService,
        IDiffCoordinatorService diffCoordinatorService,
        ISyncWorkflowService syncWorkflowService,
        IClipboardService clipboardService,
        INotificationService notificationService)
    {
        _logger = logger;
        _revisionGraphService = revisionGraphService;
        _revisionGraphLayoutService = revisionGraphLayoutService;
        _appState = appState;
        _toolNavigationService = toolNavigationService;
        _diffCoordinatorService = diffCoordinatorService;
        _syncWorkflowService = syncWorkflowService;
        _clipboardService = clipboardService;
        _notificationService = notificationService;

        Id = Title = "Revision Graph";
        IconKey = AppIconKeys.ToolRevisionGraph;

        this.WhenAnyValue(vm => vm.MaxRevisions)
            .Subscribe(value =>
            {
                int clamped = Math.Clamp(value, 10, 5000);
                if (clamped != value)
                {
                    MaxRevisions = clamped;
                }
            });

        this.WhenAnyValue(vm => vm.Nodes)
            .Select(nodes => $"{nodes.Count} nodes")
            .BindTo(this, vm => vm.ResultTotals);

        this.WhenAnyValue(vm => vm.SelectedNode, vm => vm.ShowOnlyRelatedToSelection)
            .Subscribe(_ =>
            {
                if (!_isApplyingGraph)
                {
                    RefreshRelationshipState();
                }
            });

        this.WhenAnyValue(vm => vm.SelectedNode)
            .Subscribe(SyncSelectedLaneNode);

        this.WhenAnyValue(vm => vm.SelectedLaneNode)
            .Subscribe(node =>
            {
                if (node?.Content is RevisionGraphNodeContent content && SelectedNode != content.Node)
                {
                    SelectedNode = content.Node;
                }
            });

        this.WhenAnyValue(vm => vm.LaneGraphDateMode)
            .Subscribe(_ => RebuildVisibleLaneGraphProjection());

        this.WhenAnyValue(vm => vm.HistoryMode)
            .Subscribe(mode =>
            {
                QueryCostText = mode switch
                {
                    RevisionGraphHistoryMode.Linear => "Linear mode: low cost.",
                    RevisionGraphHistoryMode.FollowBranches => "Follow branches: medium cost, broader scope.",
                    RevisionGraphHistoryMode.ContentHistory => "Content history: high cost; use selectively.",
                    _ => "Query mode selected."
                };
            });

        this.WhenAnyValue(vm => vm.ShowIntegrationLabels)
            .Subscribe(showLabels => ApplyIntegrationLabelVisibility(showLabels));

        _appState.WhenAnyValue(state => state.ActiveFileRecord)
            .Where(record => record != null)
            .Subscribe(record =>
            {
                if (record == null || record.IsDirectory)
                {
                    return;
                }

                if (IsActive || IsSelected)
                {
                    _ = LoadForRecordAsync(record);
                }
                else
                {
                    _pendingFileRecord = record;
                }
            });

    }

    [ReactiveCommand]
    private Task Refresh()
    {
        return RefreshCurrentContextAsync();
    }

    [ReactiveCommand]
    private async Task OpenChangelist()
    {
        await OpenNodeChangelist(SelectedNode);
    }

    [ReactiveCommand]
    private async Task OpenNodeChangelist(RevisionGraphNodeViewModel? node)
    {
        if (node == null || node.Change <= 0)
        {
            return;
        }

        await _toolNavigationService.OpenSubmittedChangeByIdAsync(node.Change);
    }

    [ReactiveCommand]
    private async Task OpenChangelistNumber(long change)
    {
        if (change <= 0)
        {
            return;
        }

        await _toolNavigationService.OpenSubmittedChangeByIdAsync(change);
    }

    [ReactiveCommand]
    private async Task CopyChangelistNumber(long change)
    {
        if (change <= 0)
        {
            return;
        }

        bool copied = await _clipboardService.SetTextAsync(change.ToString(CultureInfo.InvariantCulture));
        if (copied)
        {
            await _notificationService.NotifySuccess(string.Empty, "Changelist copied");
        }
    }

    [ReactiveCommand]
    private void ResetLayout()
    {
        if (Graph == null)
        {
            return;
        }

        ApplyLayout(Graph);
    }

    [ReactiveCommand]
    private async Task ShowInHistory()
    {
        await ShowNodeInHistoryAsync(SelectedNode);
    }

    public Task ShowNodeInHistoryAsync(RevisionGraphNodeViewModel? node)
    {
        return node == null
            ? Task.CompletedTask
            : _toolNavigationService.ShowInHistoryAsync(node.DepotFile);
    }

    [ReactiveCommand]
    private async Task DiffPrevious()
    {
        if (SelectedNode == null || !SelectedNode.HasPreviousRevision || string.IsNullOrWhiteSpace(SelectedNode.PreviousRevisionSpec))
        {
            return;
        }

        await _diffCoordinatorService.ShowExplicitDiffAsync(SelectedNode.PreviousRevisionSpec, SelectedNode.RevisionSpec);
    }

    [ReactiveCommand]
    private async Task DiffSelected()
    {
        List<RevisionGraphNodeViewModel> selectedNodes = ResolveSelectedNodes();
        if (selectedNodes.Count != 2)
        {
            await _notificationService.NotifyWarning("Select exactly two revisions to diff.", "Diff Selected");
            return;
        }

        RevisionGraphNodeViewModel left = selectedNodes[0];
        RevisionGraphNodeViewModel right = selectedNodes[1];
        if (!string.Equals(left.DepotFile, right.DepotFile, StringComparison.Ordinal))
        {
            await _notificationService.NotifyWarning("Diff Selected requires revisions from the same depot file.", "Diff Selected");
            return;
        }

        await _diffCoordinatorService.ShowExplicitDiffAsync(left.RevisionSpec, right.RevisionSpec);
    }

    [ReactiveCommand]
    private async Task GetRevision()
    {
        if (SelectedNode == null)
        {
            return;
        }

        await _syncWorkflowService.SyncToRevisionAsync([SelectedNode.RevisionSpec]);
    }

    [ReactiveCommand]
    private async Task BlameRevision()
    {
        if (SelectedNode == null)
        {
            return;
        }

        await _toolNavigationService.ShowBlameAsync(BlameRequest.ForFileSpec(SelectedNode.RevisionSpec));
    }

    [ReactiveCommand]
    private async Task CopyRevisionSpec()
    {
        if (SelectedNode == null)
        {
            return;
        }

        bool copied = await _clipboardService.SetTextAsync(SelectedNode.RevisionSpec);
        if (copied)
        {
            await _notificationService.NotifySuccess(string.Empty, "Revision spec copied");
        }
    }

    private async Task RefreshCurrentContextAsync()
    {
        if (_pendingFileRecord != null)
        {
            FStatRecord record = _pendingFileRecord;
            _pendingFileRecord = null;
            await LoadForRecordAsync(record);
            return;
        }

        if (_appState.ActiveFileRecord is { IsDirectory: false } activeFileRecord)
        {
            await LoadForRecordAsync(activeFileRecord);
        }
    }

    private async Task LoadForRecordAsync(FStatRecord fileRecord)
    {
        int loadVersion = Interlocked.Increment(ref _loadVersion);
        Stopwatch totalWatch = Stopwatch.StartNew();
        try
        {
            IsLoading = true;
            CurrentPath = fileRecord.DepotFile;
            StatusText = "Loading revision graph...";

            var request = new RevisionGraphRequest(
                fileRecord.DepotFile,
                MaxRevisions,
                HistoryMode,
                Direction,
                ParseFilters(IncludePathFilterText),
                ParseFilters(ExcludePathFilterText));

            _logger.Information(
                "RevisionGraphPerf LoadStart Path={DepotFile} MaxRevisions={MaxRevisions} HistoryMode={HistoryMode} Direction={Direction}",
                request.DepotFile,
                request.MaxRevisions,
                request.HistoryMode,
                request.Direction);
            Stopwatch serviceWatch = Stopwatch.StartNew();
            RevisionGraph graph = await _revisionGraphService.LoadAsync(request);
            serviceWatch.Stop();
            _logger.Information(
                "RevisionGraphPerf ServiceLoadComplete Path={DepotFile} Nodes={NodeCount} Edges={EdgeCount} Lanes={LaneCount} ElapsedMs={ElapsedMs:F1}",
                request.DepotFile,
                graph.Nodes.Count,
                graph.Edges.Count,
                graph.Lanes.Count,
                serviceWatch.Elapsed.TotalMilliseconds);
            if (loadVersion != Volatile.Read(ref _loadVersion))
            {
                return;
            }

            Stopwatch applyWatch = Stopwatch.StartNew();
            Graph = graph;
            ApplyGraph(graph);
            applyWatch.Stop();
            StatusText = graph.Nodes.Count == 0
                ? "No revisions returned for this file."
                : $"Loaded {graph.Nodes.Count} revisions across {graph.Summary.LaneCount} lanes."
                    + (graph.Summary.IsTruncated ? " Results are truncated by max revision limit." : string.Empty);
            _logger.Information(
                "RevisionGraphPerf LoadComplete Path={DepotFile} Nodes={NodeCount} Edges={EdgeCount} Lanes={LaneCount} ApplyGraphMs={ApplyGraphMs:F1} TotalMs={TotalMs:F1}",
                request.DepotFile,
                graph.Nodes.Count,
                graph.Edges.Count,
                graph.Lanes.Count,
                applyWatch.Elapsed.TotalMilliseconds,
                totalWatch.Elapsed.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load revision graph for {DepotFile}", fileRecord.DepotFile);
            StatusText = "Failed to load revision graph.";
            await _notificationService.NotifyError(ex, "Revision graph");
        }
        finally
        {
            if (loadVersion == Volatile.Read(ref _loadVersion))
            {
                IsLoading = false;
            }
        }
    }

    private void ApplyGraph(RevisionGraph graph)
    {
        _isApplyingGraph = true;
        Stopwatch totalWatch = Stopwatch.StartNew();
        long resetTicks = 0;
        long previousTicks = 0;
        long nodeTicks = 0;
        long layoutTicks = 0;
        long filterTicks = 0;
        long edgeTicks = 0;
        long indexTicks = 0;
        try
        {
            long stageStart = Stopwatch.GetTimestamp();
            SelectedLaneNode = null;
            SelectedRelationships.Clear();
            _edgesByNode = new Dictionary<RevisionGraphNodeViewModel, IReadOnlyList<RevisionGraphEdgeViewModel>>();
            _laneNodesByNode.Clear();
            resetTicks = Stopwatch.GetTimestamp() - stageStart;

            stageStart = Stopwatch.GetTimestamp();
            Dictionary<RevisionGraphNodeId, RevisionGraphNodeViewModel> nodesById = new(graph.Nodes.Count);
            Dictionary<RevisionGraphNodeId, string?> previousRevisionSpecsById = BuildPreviousRevisionSpecs(graph.Nodes);
            previousTicks = Stopwatch.GetTimestamp() - stageStart;

            stageStart = Stopwatch.GetTimestamp();
            List<RevisionGraphNodeViewModel> nodes = new(graph.Nodes.Count);
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                RevisionGraphNode node = graph.Nodes[i];
                previousRevisionSpecsById.TryGetValue(node.Id, out string? previousRevisionSpec);
                var nodeViewModel = new RevisionGraphNodeViewModel(node, previousRevisionSpec);
                nodes.Add(nodeViewModel);
                nodesById[node.Id] = nodeViewModel;
            }

            SortNodesOldestFirst(nodes);
            Nodes = nodes;
            nodeTicks = Stopwatch.GetTimestamp() - stageStart;

            stageStart = Stopwatch.GetTimestamp();
            ApplyLayout(graph);
            layoutTicks = Stopwatch.GetTimestamp() - stageStart;

            stageStart = Stopwatch.GetTimestamp();
            RebuildLaneFilters(graph);
            filterTicks = Stopwatch.GetTimestamp() - stageStart;

            stageStart = Stopwatch.GetTimestamp();
            List<RevisionGraphEdgeViewModel> edges = new(graph.Edges.Count);
            for (int i = 0; i < graph.Edges.Count; i++)
            {
                RevisionGraphEdge edge = graph.Edges[i];
                if (!nodesById.TryGetValue(edge.SourceId, out RevisionGraphNodeViewModel? sourceNode))
                {
                    continue;
                }

                if (!nodesById.TryGetValue(edge.TargetId, out RevisionGraphNodeViewModel? targetNode))
                {
                    continue;
                }

                edges.Add(new RevisionGraphEdgeViewModel(edge, sourceNode, targetNode));
            }

            Edges = edges;
            edgeTicks = Stopwatch.GetTimestamp() - stageStart;

            stageStart = Stopwatch.GetTimestamp();
            BuildRelationshipIndexes(edges);
            indexTicks = Stopwatch.GetTimestamp() - stageStart;
            SelectedNode = nodes.Count > 0 ? nodes[0] : null;
        }
        finally
        {
            _isApplyingGraph = false;
        }

        RefreshRelationshipState(forceProjection: true);
        totalWatch.Stop();
        _logger.Information(
            "RevisionGraphPerf ApplyGraphComplete Nodes={NodeCount} Edges={EdgeCount} Lanes={LaneCount} ResetMs={ResetMs:F1} PreviousMs={PreviousMs:F1} NodesMs={NodesMs:F1} LayoutMs={LayoutMs:F1} FiltersMs={FiltersMs:F1} EdgesMs={EdgesMs:F1} IndexMs={IndexMs:F1} TotalMs={TotalMs:F1}",
            graph.Nodes.Count,
            graph.Edges.Count,
            graph.Lanes.Count,
            TicksToMilliseconds(resetTicks),
            TicksToMilliseconds(previousTicks),
            TicksToMilliseconds(nodeTicks),
            TicksToMilliseconds(layoutTicks),
            TicksToMilliseconds(filterTicks),
            TicksToMilliseconds(edgeTicks),
            TicksToMilliseconds(indexTicks),
            totalWatch.Elapsed.TotalMilliseconds);
    }

    internal static void SortNodesOldestFirst(List<RevisionGraphNodeViewModel> nodes)
    {
        nodes.Sort(static (left, right) =>
        {
            int submittedCompare = left.Node.SubmittedAt.CompareTo(right.Node.SubmittedAt);
            if (submittedCompare != 0)
            {
                return submittedCompare;
            }

            int changeCompare = left.Change.CompareTo(right.Change);
            if (changeCompare != 0)
            {
                return changeCompare;
            }

            int depotCompare = string.Compare(left.DepotFile, right.DepotFile, StringComparison.Ordinal);
            return depotCompare != 0 ? depotCompare : left.Revision.CompareTo(right.Revision);
        });
    }

    private void ApplyLayout(RevisionGraph graph)
    {
        var layout = _revisionGraphLayoutService.ComputeLayout(graph);
        for (int i = 0; i < Nodes.Count; i++)
        {
            RevisionGraphNodeViewModel node = Nodes[i];
            if (layout.TryGetValue(node.Node.Id, out RevisionGraphLayoutPosition position))
            {
                node.Location = new(position.X, position.Y);
            }
        }
    }

    private void RefreshRelationshipState(bool forceProjection = false)
    {
        Stopwatch watch = Stopwatch.StartNew();
        SelectedRelationships.Clear();

        bool hasSelection = SelectedNode != null;
        HashSet<string> visibleLanes = GetVisibleLaneSet();
        HashSet<RevisionGraphNodeViewModel> relatedNodes = [];
        HashSet<RevisionGraphEdgeViewModel> selectedEdges = [];
        if (SelectedNode != null && _edgesByNode.TryGetValue(SelectedNode, out IReadOnlyList<RevisionGraphEdgeViewModel>? edges))
        {
            for (int i = 0; i < edges.Count; i++)
            {
                RevisionGraphEdgeViewModel edge = edges[i];
                selectedEdges.Add(edge);
                relatedNodes.Add(edge.SourceNode);
                relatedNodes.Add(edge.TargetNode);
            }
        }

        for (int i = 0; i < Nodes.Count; i++)
        {
            RevisionGraphNodeViewModel node = Nodes[i];
            bool laneVisible = visibleLanes.Contains(node.DepotFile);
            bool related = !hasSelection || relatedNodes.Contains(node);
            node.IsVisible = laneVisible && (!ShowOnlyRelatedToSelection || related);
        }

        for (int i = 0; i < Edges.Count; i++)
        {
            RevisionGraphEdgeViewModel edge = Edges[i];
            bool laneVisible = visibleLanes.Contains(edge.SourceNode.DepotFile) && visibleLanes.Contains(edge.TargetNode.DepotFile);
            bool related = hasSelection && selectedEdges.Contains(edge);
            edge.SetHighlightState(ShowOnlyRelatedToSelection && related, ShowOnlyRelatedToSelection && hasSelection);

            edge.IsVisible = laneVisible && (!ShowOnlyRelatedToSelection || !hasSelection || related);
            if (related && edge.IsVisible)
            {
                SelectedRelationships.Add(edge);
            }
        }

        SelectedRelationship = SelectedRelationships.FirstOrDefault();
        bool rebuildProjection = forceProjection || ShowOnlyRelatedToSelection || _lastProjectionUsedRelatedOnly;
        _lastProjectionUsedRelatedOnly = ShowOnlyRelatedToSelection;
        if (rebuildProjection)
        {
            RebuildVisibleLaneGraphProjection();
        }

        _logger.Information(
            "RevisionGraphPerf RelationshipRefreshComplete Selected={SelectedRevision} ShowOnlyRelated={ShowOnlyRelated} Nodes={NodeCount} Edges={EdgeCount} SelectedEdges={SelectedEdgeCount} RebuiltProjection={RebuiltProjection} ElapsedMs={ElapsedMs:F1}",
            SelectedNode?.RevisionSpec ?? string.Empty,
            ShowOnlyRelatedToSelection,
            Nodes.Count,
            Edges.Count,
            SelectedRelationships.Count,
            rebuildProjection,
            watch.Elapsed.TotalMilliseconds);
    }

    private void RebuildVisibleLaneGraphProjection()
    {
        Stopwatch totalWatch = Stopwatch.StartNew();
        long sortTicks;
        long axisTicks;
        long laneTicks;
        long nodeTicks;
        long edgeTicks;
        long assignTicks;
        long stageStart = Stopwatch.GetTimestamp();
        List<RevisionGraphNodeViewModel> graphNodes = [.. Nodes];
        graphNodes.Sort(static (left, right) =>
        {
            int depotCompare = string.Compare(left.DepotFile, right.DepotFile, StringComparison.Ordinal);
            if (depotCompare != 0)
            {
                return depotCompare;
            }

            long leftColumn = GetColumnKey(left.Node);
            long rightColumn = GetColumnKey(right.Node);
            int columnCompare = leftColumn.CompareTo(rightColumn);
            return columnCompare != 0 ? columnCompare : left.Revision.CompareTo(right.Revision);
        });
        sortTicks = Stopwatch.GetTimestamp() - stageStart;

        stageStart = Stopwatch.GetTimestamp();
        Dictionary<long, int> columnIndexes = Graph == null
            ? []
            : BuildColumnIndexes(Graph.Nodes);
        var laneGraphModel = new LaneGraphModel();
        var columnAxis = new DiscreteColumnAxis<long>(
            [.. columnIndexes.Keys.Order()],
            GetColumnWidth(),
            static column => column > 0 ? column.ToString() : string.Empty);
        laneGraphModel.ColumnAxis = columnAxis;
        axisTicks = Stopwatch.GetTimestamp() - stageStart;

        stageStart = Stopwatch.GetTimestamp();
        Dictionary<string, Lane> lanesByDepotFile = BuildLanes(laneGraphModel);
        laneTicks = Stopwatch.GetTimestamp() - stageStart;

        stageStart = Stopwatch.GetTimestamp();
        Dictionary<RevisionGraphNodeViewModel, LaneNode> graphNodesByNode = new(graphNodes.Count);
        for (int i = 0; i < graphNodes.Count; i++)
        {
            RevisionGraphNodeViewModel node = graphNodes[i];
            long columnKey = GetColumnKey(node.Node);
            if (!columnIndexes.TryGetValue(columnKey, out int columnIndex)
                || !lanesByDepotFile.TryGetValue(node.DepotFile, out Lane? lane))
            {
                continue;
            }

            var content = new RevisionGraphNodeContent(
                node,
                node.GraphNodeLabel,
                GetLaneNodeBrush(lane),
                $"{node.RevisionSpec}  {node.Action} by {node.User}");
            var graphNode = new LaneNode(node.DepotFile, columnIndex, content: content)
            {
                IsVisible = node.IsVisible
            };
            laneGraphModel.Nodes.Add(graphNode);
            graphNodesByNode[node] = graphNode;
        }
        nodeTicks = Stopwatch.GetTimestamp() - stageStart;

        stageStart = Stopwatch.GetTimestamp();
        for (int i = 0; i < Edges.Count; i++)
        {
            RevisionGraphEdgeViewModel edge = Edges[i];
            if (!edge.IsVisible
                || string.Equals(edge.SourceNode.DepotFile, edge.TargetNode.DepotFile, StringComparison.Ordinal)
                || !graphNodesByNode.TryGetValue(edge.SourceNode, out LaneNode? sourceNode)
                || !graphNodesByNode.TryGetValue(edge.TargetNode, out LaneNode? targetNode))
            {
                continue;
            }

            LaneEdge laneEdge = new(sourceNode, targetNode, edge)
            {
                Brush = Brush.Parse(edge.Stroke),
                Thickness = edge.StrokeThickness,
                Opacity = edge.Opacity
            };
            laneGraphModel.Edges.Add(laneEdge);
        }
        edgeTicks = Stopwatch.GetTimestamp() - stageStart;

        stageStart = Stopwatch.GetTimestamp();
        _laneNodesByNode = graphNodesByNode;
        LaneGraphModel = laneGraphModel;
        SyncSelectedLaneNode(SelectedNode);
        assignTicks = Stopwatch.GetTimestamp() - stageStart;
        totalWatch.Stop();
        _logger.Information(
            "RevisionGraphPerf ProjectionComplete SourceNodes={SourceNodeCount} SourceEdges={SourceEdgeCount} ProjectedLanes={ProjectedLaneCount} ProjectedNodes={ProjectedNodeCount} ProjectedEdges={ProjectedEdgeCount} Columns={ColumnCount} SortMs={SortMs:F1} AxisMs={AxisMs:F1} LanesMs={LanesMs:F1} NodesMs={NodesMs:F1} EdgesMs={EdgesMs:F1} AssignMs={AssignMs:F1} TotalMs={TotalMs:F1}",
            Nodes.Count,
            Edges.Count,
            laneGraphModel.Lanes.Count,
            laneGraphModel.Nodes.Count,
            laneGraphModel.Edges.Count,
            columnAxis.ColumnCount,
            TicksToMilliseconds(sortTicks),
            TicksToMilliseconds(axisTicks),
            TicksToMilliseconds(laneTicks),
            TicksToMilliseconds(nodeTicks),
            TicksToMilliseconds(edgeTicks),
            TicksToMilliseconds(assignTicks),
            totalWatch.Elapsed.TotalMilliseconds);
    }

    private Dictionary<string, Lane> BuildLanes(LaneGraphModel laneGraphModel)
    {
        Dictionary<string, Lane> lanesByDepotFile = new(StringComparer.Ordinal);
        HashSet<string> visibleLanes = GetVisibleLaneSet();
        IReadOnlyList<RevisionGraphLane> graphLanes = Graph?.Lanes ?? [];
        for (int i = 0; i < graphLanes.Count; i++)
        {
            string depotFile = graphLanes[i].DepotFile;
            if (!visibleLanes.Contains(depotFile))
            {
                continue;
            }

            var lane = new Lane(depotFile, new RevisionGraphLaneContent(depotFile, GetLaneBrush(i)))
            {
                IsVisible = visibleLanes.Contains(depotFile)
            };
            laneGraphModel.Lanes.Add(lane);
            lanesByDepotFile[depotFile] = lane;
        }

        return lanesByDepotFile;
    }

    private static Dictionary<long, int> BuildColumnIndexes(IReadOnlyList<RevisionGraphNode> nodes)
    {
        List<long> columnKeys = new(nodes.Count);
        HashSet<long> seen = [];
        for (int i = 0; i < nodes.Count; i++)
        {
            long columnKey = GetColumnKey(nodes[i]);
            if (seen.Add(columnKey))
            {
                columnKeys.Add(columnKey);
            }
        }

        columnKeys.Sort();
        Dictionary<long, int> columnIndexes = new(columnKeys.Count);
        for (int i = 0; i < columnKeys.Count; i++)
        {
            columnIndexes[columnKeys[i]] = i;
        }

        return columnIndexes;
    }

    private static long GetColumnKey(RevisionGraphNode node)
    {
        return node.Change > 0 ? node.Change : node.Revision;
    }

    private static double TicksToMilliseconds(long ticks)
    {
        return ticks * 1000d / Stopwatch.Frequency;
    }

    private double GetColumnWidth()
    {
        return LaneGraphDateMode switch
        {
            DateModes.Weekly => 96d,
            DateModes.Monthly => 72d,
            DateModes.Seasonally => 48d,
            DateModes.Yearly => 32d,
            _ => 72d
        };
    }

    private static IBrush GetLaneNodeBrush(Lane lane)
    {
        return lane.Content is RevisionGraphLaneContent content
            ? content.Brush
            : ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue);
    }

    private static IBrush GetLaneBrush(int index)
    {
        string key = (index % 5) switch
        {
            0 => AppBrushKeys.AccentPrimary,
            1 => AppBrushKeys.Success,
            2 => AppBrushKeys.Warning,
            3 => AppBrushKeys.Info,
            _ => AppBrushKeys.TextSubtle
        };
        return ThemeResourceResolver.ResolveBrush(key, Brushes.Gray);
    }

    private void SyncSelectedLaneNode(RevisionGraphNodeViewModel? selectedNode)
    {
        if (selectedNode == null)
        {
            SelectedLaneNode = null;
            return;
        }

        if (_laneNodesByNode.TryGetValue(selectedNode, out LaneNode? node))
        {
            if (!ReferenceEquals(SelectedLaneNode, node))
            {
                SelectedLaneNode = node;
            }

            return;
        }

        SelectedLaneNode = null;
    }

    private void ApplyIntegrationLabelVisibility(bool showLabels)
    {
        for (int i = 0; i < Edges.Count; i++)
        {
            Edges[i].SetShowLabel(showLabels);
        }
    }

    private void BuildRelationshipIndexes(IReadOnlyList<RevisionGraphEdgeViewModel> edges)
    {
        Dictionary<RevisionGraphNodeViewModel, List<RevisionGraphEdgeViewModel>> mutable = new(Nodes.Count);
        for (int i = 0; i < edges.Count; i++)
        {
            RevisionGraphEdgeViewModel edge = edges[i];
            AddEdge(mutable, edge.SourceNode, edge);
            AddEdge(mutable, edge.TargetNode, edge);
        }

        Dictionary<RevisionGraphNodeViewModel, IReadOnlyList<RevisionGraphEdgeViewModel>> indexed = new(mutable.Count);
        foreach ((RevisionGraphNodeViewModel node, List<RevisionGraphEdgeViewModel> nodeEdges) in mutable)
        {
            indexed[node] = nodeEdges;
        }

        _edgesByNode = indexed;
    }

    private static void AddEdge(
        Dictionary<RevisionGraphNodeViewModel, List<RevisionGraphEdgeViewModel>> indexedEdges,
        RevisionGraphNodeViewModel node,
        RevisionGraphEdgeViewModel edge)
    {
        if (!indexedEdges.TryGetValue(node, out List<RevisionGraphEdgeViewModel>? edges))
        {
            edges = [];
            indexedEdges[node] = edges;
        }

        edges.Add(edge);
    }

    private void RebuildLaneFilters(RevisionGraph graph)
    {
        Dictionary<string, bool> existing = LaneFilters.ToDictionary(lane => lane.DepotFile, lane => lane.IsVisible, StringComparer.Ordinal);
        LaneFilters.Clear();
        for (int i = 0; i < graph.Lanes.Count; i++)
        {
            RevisionGraphLane lane = graph.Lanes[i];
            bool isVisible = !existing.TryGetValue(lane.DepotFile, out bool persisted) || persisted;
            var laneViewModel = new RevisionGraphLaneFilterItemViewModel(lane.DepotFile, isVisible);
            laneViewModel.WhenAnyValue(x => x.IsVisible)
                .Subscribe(_ =>
                {
                    if (!_isApplyingGraph)
                    {
                        RefreshRelationshipState();
                    }
                });
            LaneFilters.Add(laneViewModel);
        }
    }

    private HashSet<string> GetVisibleLaneSet()
    {
        HashSet<string> lanes = new(StringComparer.Ordinal);
        for (int i = 0; i < LaneFilters.Count; i++)
        {
            RevisionGraphLaneFilterItemViewModel lane = LaneFilters[i];
            if (lane.IsVisible)
            {
                lanes.Add(lane.DepotFile);
            }
        }

        if (lanes.Count == 0 && Graph != null)
        {
            for (int i = 0; i < Graph.Lanes.Count; i++)
            {
                lanes.Add(Graph.Lanes[i].DepotFile);
            }
        }

        return lanes;
    }

    private static IReadOnlyList<string> ParseFilters(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        string[] parts = raw.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return [];
        }

        return parts;
    }

    private static Dictionary<RevisionGraphNodeId, string?> BuildPreviousRevisionSpecs(IReadOnlyList<RevisionGraphNode> nodes)
    {
        Dictionary<string, List<RevisionGraphNode>> nodesByDepotFile = new(StringComparer.Ordinal);
        for (int i = 0; i < nodes.Count; i++)
        {
            RevisionGraphNode node = nodes[i];
            if (!nodesByDepotFile.TryGetValue(node.DepotFile, out List<RevisionGraphNode>? laneNodes))
            {
                laneNodes = [];
                nodesByDepotFile[node.DepotFile] = laneNodes;
            }

            laneNodes.Add(node);
        }

        Dictionary<RevisionGraphNodeId, string?> previousById = new(nodes.Count);
        foreach ((string depotFile, List<RevisionGraphNode> laneNodes) in nodesByDepotFile)
        {
            laneNodes.Sort(static (left, right) => right.Revision.CompareTo(left.Revision));
            for (int i = 0; i < laneNodes.Count; i++)
            {
                previousById[laneNodes[i].Id] = i + 1 < laneNodes.Count
                    ? $"{depotFile}#{laneNodes[i + 1].Revision}"
                    : null;
            }
        }

        return previousById;
    }

    private List<RevisionGraphNodeViewModel> ResolveSelectedNodes()
    {
        List<RevisionGraphNodeViewModel> selected = [];
        for (int i = 0; i < Nodes.Count; i++)
        {
            RevisionGraphNodeViewModel node = Nodes[i];
            if (node.IsSelected)
            {
                selected.Add(node);
            }
        }

        if (selected.Count == 0 && SelectedNode != null)
        {
            selected.Add(SelectedNode);
        }

        selected.Sort(static (left, right) => right.Revision.CompareTo(left.Revision));
        return selected;
    }

}
