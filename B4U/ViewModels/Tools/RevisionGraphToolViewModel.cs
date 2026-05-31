using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
using ReactiveUI.SourceGenerators;
using Serilog;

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
    private int _loadVersion;

    [Reactive] private string _currentPath = string.Empty;
    [Reactive] private string _statusText = "Select a file and open Revision Graph.";
    [Reactive] private int _maxRevisions = 200;
    [Reactive] private RevisionGraphNodeViewModel? _selectedNode;
    [Reactive] private RevisionGraphEdgeViewModel? _selectedRelationship;
    [Reactive] private string _resultTotals = "0 nodes";
    [Reactive] private RevisionGraphHistoryMode _historyMode = RevisionGraphHistoryMode.Linear;
    [Reactive] private RevisionGraphDirection _direction = RevisionGraphDirection.AncestorsAndDescendants;
    [Reactive] private string _includePathFilterText = string.Empty;
    [Reactive] private string _excludePathFilterText = string.Empty;
    [Reactive] private string _queryCostText = "Linear mode: low cost.";
    [Reactive] private bool _showOnlyRelatedToSelection;
    [Reactive] private bool _showIntegrationLabels = true;

    public ObservableCollection<RevisionGraphNodeViewModel> Nodes { get; } = [];
    public ObservableCollection<RevisionGraphEdgeViewModel> Edges { get; } = [];
    public ObservableCollection<RevisionGraphEdgeViewModel> SelectedRelationships { get; } = [];
    public ObservableCollection<RevisionGraphLaneFilterItemViewModel> LaneFilters { get; } = [];
    public IReadOnlyList<RevisionGraphHistoryMode> HistoryModeOptions { get; } =
    [
        RevisionGraphHistoryMode.Linear,
        RevisionGraphHistoryMode.FollowBranches,
        RevisionGraphHistoryMode.ContentHistory
    ];
    public IReadOnlyList<RevisionGraphDirection> DirectionOptions { get; } =
    [
        RevisionGraphDirection.AncestorsAndDescendants,
        RevisionGraphDirection.AncestorsOnly,
        RevisionGraphDirection.DescendantsOnly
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

        this.WhenAnyValue(vm => vm.Nodes.Count)
            .Select(count => $"{count} nodes")
            .BindTo(this, vm => vm.ResultTotals);

        this.WhenAnyValue(vm => vm.SelectedNode, vm => vm.ShowOnlyRelatedToSelection)
            .Subscribe(_ => RefreshRelationshipState());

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
        if (SelectedNode == null)
        {
            return;
        }

        await _toolNavigationService.ShowInHistoryAsync(SelectedNode.DepotFile);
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

            RevisionGraph graph = await _revisionGraphService.LoadAsync(request);
            if (loadVersion != Volatile.Read(ref _loadVersion))
            {
                return;
            }

            Graph = graph;
            ApplyGraph(graph);
            StatusText = graph.Nodes.Count == 0
                ? "No revisions returned for this file."
                : $"Loaded {graph.Nodes.Count} revisions across {graph.Summary.LaneCount} lanes."
                    + (graph.Summary.IsTruncated ? " Results are truncated by max revision limit." : string.Empty);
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
        Edges.Clear();
        Nodes.Clear();
        Dictionary<RevisionGraphNodeId, RevisionGraphNodeViewModel> nodesById = new(graph.Nodes.Count);
        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            RevisionGraphNode node = graph.Nodes[i];
            string? previousRevisionSpec = i + 1 < graph.Nodes.Count
                ? $"{graph.Nodes[i + 1].DepotFile}#{graph.Nodes[i + 1].Revision}"
                : null;
            var nodeViewModel = new RevisionGraphNodeViewModel(node, previousRevisionSpec);
            Nodes.Add(nodeViewModel);
            nodesById[node.Id] = nodeViewModel;
        }

        ApplyLayout(graph);
        RebuildLaneFilters(graph);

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

            Edges.Add(new RevisionGraphEdgeViewModel(edge, sourceNode, targetNode));
        }

        RefreshRelationshipState();
        SelectedNode = Nodes.FirstOrDefault();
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

    private void RefreshRelationshipState()
    {
        SelectedRelationships.Clear();

        bool hasSelection = SelectedNode != null;
        HashSet<string> visibleLanes = GetVisibleLaneSet();
        for (int i = 0; i < Nodes.Count; i++)
        {
            RevisionGraphNodeViewModel node = Nodes[i];
            bool laneVisible = visibleLanes.Contains(node.DepotFile);
            bool related = !hasSelection || node == SelectedNode || IsNodeRelated(node);
            node.IsVisible = laneVisible && (!ShowOnlyRelatedToSelection || related);
            node.Opacity = hasSelection && node != SelectedNode && !related ? 0.25d : 1d;
        }

        for (int i = 0; i < Edges.Count; i++)
        {
            RevisionGraphEdgeViewModel edge = Edges[i];
            bool laneVisible = visibleLanes.Contains(edge.SourceNode.DepotFile) && visibleLanes.Contains(edge.TargetNode.DepotFile);
            bool related = hasSelection && SelectedNode != null && edge.IsRelatedTo(SelectedNode);
            edge.SetHighlightState(related, hasSelection);
            edge.IsVisible = laneVisible && (!ShowOnlyRelatedToSelection || !hasSelection || related);
            if (related && edge.IsVisible)
            {
                SelectedRelationships.Add(edge);
            }
        }

        SelectedRelationship = SelectedRelationships.FirstOrDefault();
    }

    private void ApplyIntegrationLabelVisibility(bool showLabels)
    {
        for (int i = 0; i < Edges.Count; i++)
        {
            Edges[i].SetShowLabel(showLabels);
        }
    }

    private bool IsNodeRelated(RevisionGraphNodeViewModel node)
    {
        if (SelectedNode == null)
        {
            return false;
        }

        for (int i = 0; i < Edges.Count; i++)
        {
            RevisionGraphEdgeViewModel edge = Edges[i];
            if ((edge.SourceNode == SelectedNode && edge.TargetNode == node) ||
                (edge.TargetNode == SelectedNode && edge.SourceNode == node))
            {
                return true;
            }
        }

        return false;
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
                .Subscribe(_ => RefreshRelationshipState());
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
