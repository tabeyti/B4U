using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using B4U.Common;
using B4U.Configuration;
using B4U.Models.Streams;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels.Dialogs;
using Ursa.Controls;
using DynamicData;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using B4U.LaneGrapher.LaneGraph;

namespace B4U.ViewModels.Tools.Streams;

public enum StreamsViewMode
{
    List,
    Tree,
    Graph
}

public partial class StreamsToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly IStreamService _streamService;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly IClipboardService _clipboardService;
    private readonly IStreamWorkspaceService _streamWorkspaceService;
    private readonly IStreamGraphLayoutService _streamGraphLayoutService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly ConnectionManager _connectionManager;
    private readonly AppState _appState;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private bool _hasLoaded;
    private bool _isSynchronizingSelection;

    public ObservableCollection<StreamRecord> AllStreams { get; } = [];
    public ObservableCollection<StreamRecord> DisplayableStreams { get; } = [];
    public ObservableCollection<StreamTreeItemViewModel> StreamRoots { get; } = [];
    public ObservableCollection<StreamGraphNodeViewModel> GraphNodes { get; } = [];
    public ObservableCollection<StreamGraphEdgeViewModel> GraphEdges { get; } = [];
    public LaneGraphModel StreamLaneGraphModel { get; } = new();

    public FlatTreeDataGridSource<StreamRecord> ListSource { get; }
    public HierarchicalTreeDataGridSource<StreamTreeItemViewModel> TreeSource { get; }
    public IReadOnlyList<SelectionListOption> ViewModeOptions { get; } =
    [
        new SelectionListOption("List", StreamsViewMode.List, AppIconKeys.EntityList),
        new SelectionListOption("Tree", StreamsViewMode.Tree, AppIconKeys.EntityBranch),
        new SelectionListOption("Graph", StreamsViewMode.Graph, AppIconKeys.ToolRevisionGraph)
    ];

    [Reactive] private object? _currentSource;
    [Reactive] private StreamRecord? _selectedStream;
    [Reactive] private StreamsViewMode _viewMode = StreamsViewMode.List;
    [Reactive] private SelectionListOption? _selectedViewModeOption;
    [Reactive] private string _depotFilter = string.Empty;
    [Reactive] private string _mainlineFilter = string.Empty;
    [Reactive] private string _ownerFilter = string.Empty;
    [Reactive] private string _typeFilter = string.Empty;
    [Reactive] private string _parentFilter = string.Empty;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private bool _showDeleted;
    [Reactive] private bool _showUnloadedTaskStreams;
    [Reactive] private int _maxResults = 1000;
    [Reactive] private bool _canWorkInSelectedStream;
    [Reactive] private string _resultTotals = string.Empty;
    [Reactive] private StreamGraphNodeViewModel? _selectedGraphNode;
    [Reactive] private LaneNode? _selectedLaneNode;
    [Reactive] private string _selectedStreamHintText = "Select a stream to query merge/copy hints.";
    [Reactive] private bool _isLoadingStreamHints;
    [Reactive] private double _graphNodeWidth = StreamGraphNodeViewModel.NodeWidth;
    private int _hintLoadVersion;
    public bool IsTreeMode => ViewMode == StreamsViewMode.Tree;
    public bool IsGraphMode => ViewMode == StreamsViewMode.Graph;

    public StreamsToolViewModel(
        ILogger logger,
        IStreamService streamService,
        INotificationService notificationService,
        IDialogService dialogService,
        IClipboardService clipboardService,
        IStreamWorkspaceService streamWorkspaceService,
        IStreamGraphLayoutService streamGraphLayoutService,
        IToolNavigationService toolNavigationService,
        ConnectionManager connectionManager,
        AppState appState,
        UserSettings userSettings)
    {
        _logger = logger;
        _streamService = streamService;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _clipboardService = clipboardService;
        _streamWorkspaceService = streamWorkspaceService;
        _streamGraphLayoutService = streamGraphLayoutService;
        _toolNavigationService = toolNavigationService;
        _connectionManager = connectionManager;
        _appState = appState;
        _maxResults = Math.Max(userSettings.DefaultPageSize, 1000);

        IconKey = AppIconKeys.ToolStreams;
        Id = Title = "Streams";

        ListSource = BuildListSource();
        TreeSource = BuildTreeSource();
        CurrentSource = ListSource;

        ListSource.RowSelection!.SingleSelect = true;
        ListSource.RowSelection.SelectionChanged += OnListSelectionChanged;
        TreeSource.RowSelection!.SingleSelect = true;
        TreeSource.RowSelection.SelectionChanged += OnTreeSelectionChanged;
        SelectedViewModeOption = ResolveViewModeOption(ViewMode);

        this.WhenAnyValue(
                vm => vm.ViewMode,
                vm => vm.DisplayableStreams.Count,
                vm => vm.AllStreams.Count,
                (viewMode, displayable, total) => viewMode == StreamsViewMode.Graph
                    ? $"{GraphNodes.Count} / {total}"
                    : $"{(viewMode == StreamsViewMode.Tree ? StreamRoots.Count : displayable)} / {total}")
            .BindTo(this, vm => vm.ResultTotals);

        this.WhenAnyValue(vm => vm.ViewMode)
            .Subscribe(mode =>
            {
                CurrentSource = mode == StreamsViewMode.Tree ? TreeSource : ListSource;
                this.RaisePropertyChanged(nameof(IsTreeMode));
                this.RaisePropertyChanged(nameof(IsGraphMode));
                SelectionListOption resolved = ResolveViewModeOption(mode);
                if (!ReferenceEquals(SelectedViewModeOption, resolved))
                {
                    SelectedViewModeOption = resolved;
                }
                if (mode == StreamsViewMode.Graph)
                {
                    BuildGraphNodes(SelectedStream);
                }
            });

        this.WhenAnyValue(vm => vm.SelectedViewModeOption)
            .Where(option => option is not null)
            .Subscribe(option =>
            {
                if (option!.Value is StreamsViewMode selectedMode && selectedMode != ViewMode)
                {
                    ViewMode = selectedMode;
                }
            });

        this.WhenAnyValue(vm => vm.SelectedGraphNode)
            .Subscribe(node =>
            {
                Stopwatch watch = Stopwatch.StartNew();
                ApplyGraphSelection(node);
                double applyMs = watch.Elapsed.TotalMilliseconds;
                SyncSelectedLaneNode(node);
                double syncMs = watch.Elapsed.TotalMilliseconds - applyMs;
                LaneGraphDiagnostics.Information(
                    "StreamsLaneGraphSelection Selected={SelectedStream} GraphNodes={NodeCount} GraphEdges={EdgeCount} ApplySelectionMs={ApplySelectionMs:F3} SyncLaneNodeMs={SyncLaneNodeMs:F3} TotalMs={TotalMs:F3}",
                    node?.Path ?? string.Empty,
                    GraphNodes.Count,
                    GraphEdges.Count,
                    applyMs,
                    syncMs,
                    watch.Elapsed.TotalMilliseconds);
                _ = LoadSelectedStreamHintsAsync(node?.Stream);
            });

        this.WhenAnyValue(vm => vm.SelectedLaneNode)
            .Subscribe(node =>
            {
                if (node?.Content is StreamLaneGraphNodeContent content
                    && !ReferenceEquals(SelectedGraphNode, content.Node))
                {
                    SelectedGraphNode = content.Node;
                }
            });

        this.WhenAnyValue(vm => vm.GraphNodeWidth)
            .Subscribe(width =>
            {
                double clamped = Math.Clamp(width, 200d, 360d);
                if (Math.Abs(clamped - width) > 0.1d)
                {
                    GraphNodeWidth = clamped;
                    return;
                }

                for (int i = 0; i < GraphNodes.Count; i++)
                {
                    GraphNodes[i].Width = clamped;
                }

                if (IsGraphMode)
                {
                    RebuildStreamLaneGraphProjection();
                    SyncSelectedLaneNode(SelectedGraphNode);
                }
            });

        Observable.Merge(
                this.WhenAnyValue(vm => vm.DepotFilter).Select(_ => 0),
                this.WhenAnyValue(vm => vm.MainlineFilter).Select(_ => 0),
                this.WhenAnyValue(vm => vm.OwnerFilter).Select(_ => 0),
                this.WhenAnyValue(vm => vm.TypeFilter).Select(_ => 0),
                this.WhenAnyValue(vm => vm.ParentFilter).Select(_ => 0),
                this.WhenAnyValue(vm => vm.TextFilter).Select(_ => 0),
                this.WhenAnyValue(vm => vm.ShowDeleted).Select(_ => 0),
                this.WhenAnyValue(vm => vm.ShowUnloadedTaskStreams).Select(_ => 0),
                this.WhenAnyValue(vm => vm.MaxResults).Select(_ => 0))
            .Throttle(TimeSpan.FromMilliseconds(250), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ =>
            {
                Task ignored = Refresh();
            });

        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (isActive, isSelected) => isActive || isSelected)
            .Where(isVisible => isVisible)
            .Subscribe(_ =>
            {
                if (!_hasLoaded && _connectionManager.ActiveConnection is not null)
                {
                    Task ignored = Refresh();
                }
            });
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        await _refreshGate.WaitAsync();
        try
        {
            IsLoading = true;
            StreamQuery query = BuildQuery();
            IReadOnlyList<StreamRecord> streams = await _streamService.GetStreamsAsync(query);
            string currentStream = _appState.UserInfo.ClientStream ?? string.Empty;
            foreach (StreamRecord stream in streams)
            {
                stream.IsCurrentWorkspaceStream = string.Equals(
                    stream.Stream,
                    currentStream,
                    StringComparison.OrdinalIgnoreCase);
            }

            AllStreams.Clear();
            AllStreams.AddRange(streams);
            RefreshDisplay();
            _hasLoaded = true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to refresh streams");
            await _notificationService.NotifyError(ex, "Failed to refresh streams");
        }
        finally
        {
            IsLoading = false;
            _refreshGate.Release();
        }
    }

    [ReactiveCommand]
    private async Task ViewStreamSpec(StreamRecord? stream)
    {
        try
        {
            StreamRecord? target = stream ?? SelectedStream;
            if (target is null)
            {
                await _notificationService.NotifyWarning("Select a stream first.", "Stream Spec");
                return;
            }

            StreamSpecRecord? spec = await _streamService.GetStreamSpecAsync(target.Stream);
            if (spec is null)
            {
                await _notificationService.NotifyWarning($"Could not load {target.Stream}.", "Stream Spec");
                return;
            }

            await _dialogService.ShowStreamSpecDialogAsync(spec, StreamSpecDialogMode.ReadOnly);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show stream spec dialog");
            await _notificationService.NotifyError(ex, "Failed to show stream spec");
        }
    }

    [ReactiveCommand]
    private async Task EditStreamSpec(StreamRecord? stream)
    {
        try
        {
            StreamRecord? target = stream ?? SelectedStream;
            if (target is null)
            {
                await _notificationService.NotifyWarning("Select a stream first.", "Stream Spec");
                return;
            }

            bool confirmed = await _dialogService.ShowConfirmationAsync(
                $"Public stream edits update the stream spec without checking it out. Continue editing {target.Stream}?",
                "Edit Stream");
            if (!confirmed)
            {
                return;
            }

            StreamSpecRecord? spec = await _streamService.GetStreamSpecAsync(target.Stream);
            if (spec is null)
            {
                await _notificationService.NotifyWarning($"Could not load {target.Stream}.", "Stream Spec");
                return;
            }

            StreamSpecRecord? updated = await _dialogService.ShowStreamSpecDialogAsync(spec, StreamSpecDialogMode.Edit);
            if (updated is null)
            {
                return;
            }

            SpecSaveResult save = await _streamService.SaveStreamSpecAsync(updated);
            if (!save.Success)
            {
                await _notificationService.NotifyError(save.Message, "Stream Spec");
                return;
            }

            await _notificationService.NotifySuccess("Stream spec saved.", "Stream Spec");
            await Refresh();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to edit stream spec");
            await _notificationService.NotifyError(ex, "Failed to save stream spec");
        }
    }

    [ReactiveCommand]
    private async Task CreateStreamFrom(StreamRecord? stream)
    {
        try
        {
            StreamRecord? target = stream ?? SelectedStream;
            if (target is null)
            {
                await _notificationService.NotifyWarning("Select a parent stream first.", "Create Stream");
                return;
            }

            string depot = target.Stream.Trim('/').Split('/').FirstOrDefault() ?? "streamDepot";
            var seed = new StreamSpecRecord
            {
                Stream = $"//{depot}/new-stream",
                Parent = target.Stream,
                Type = string.Equals(target.Type, "mainline", StringComparison.OrdinalIgnoreCase) ? "development" : target.Type,
                ParentView = string.IsNullOrWhiteSpace(target.ParentView) ? "inherit" : target.ParentView,
                Owner = _appState.UserInfo.UserName ?? string.Empty,
                Name = string.Empty
            };

            StreamSpecRecord? created = await _dialogService.ShowStreamSpecDialogAsync(seed, StreamSpecDialogMode.Create);
            if (created is null)
            {
                return;
            }

            SpecSaveResult save = await _streamService.SaveStreamSpecAsync(created);
            if (!save.Success)
            {
                await _notificationService.NotifyError(save.Message, "Create Stream");
                return;
            }

            await _notificationService.NotifySuccess("Stream created.", "Create Stream");
            await Refresh();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to create stream");
            await _notificationService.NotifyError(ex, "Failed to create stream");
        }
    }

    [ReactiveCommand]
    private async Task CopyStreamLocation(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is null || string.IsNullOrWhiteSpace(target.Stream))
        {
            await _notificationService.NotifyWarning("Select a stream first.", "Copy Stream Location");
            return;
        }

        bool copied = await _clipboardService.SetTextAsync(target.Stream);
        if (copied)
        {
            await _notificationService.NotifySuccess("Stream path copied.", "Copy Stream Location");
        }
    }

    [ReactiveCommand]
    private async Task CheckOutStream(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is null)
        {
            await _notificationService.NotifyWarning("Select a stream first.", "Check Out Stream");
            return;
        }

        if (!CanPrivateEdit(target))
        {
            return;
        }

        StreamCommandResult checkout = await _streamService.CheckOutCurrentStreamSpecAsync();
        if (!checkout.Success)
        {
            await _notificationService.NotifyError(checkout.Message, "Check Out Stream");
            return;
        }

        await _notificationService.NotifySuccess("Stream spec checked out.", "Check Out Stream");
    }

    [ReactiveCommand]
    private async Task CheckOutAndEditStream(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is null)
        {
            await _notificationService.NotifyWarning("Select a stream first.", "Check Out and Edit");
            return;
        }

        if (!CanPrivateEdit(target))
        {
            return;
        }

        StreamCommandResult checkout = await _streamService.CheckOutCurrentStreamSpecAsync();
        if (!checkout.Success)
        {
            await _notificationService.NotifyError(checkout.Message, "Check Out and Edit");
            return;
        }

        StreamSpecRecord? openedSpec = await _streamService.GetStreamSpecAsync(target.Stream);
        if (openedSpec is null)
        {
            await _notificationService.NotifyWarning("Stream spec was checked out but could not be loaded.", "Check Out and Edit");
            return;
        }

        StreamSpecRecord? updated = await _dialogService.ShowStreamSpecDialogAsync(openedSpec, StreamSpecDialogMode.Edit);
        if (updated is null)
        {
            return;
        }

        SpecSaveResult save = await _streamService.SaveStreamSpecAsync(updated);
        if (!save.Success)
        {
            await _notificationService.NotifyError(save.Message, "Check Out and Edit");
            return;
        }

        await _notificationService.NotifySuccess("Checked out stream spec saved.", "Check Out and Edit");
        await Refresh();
    }

    [ReactiveCommand]
    private async Task CheckOutAndConvertToNoInherit(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is null)
        {
            await _notificationService.NotifyWarning("Select a stream first.", "Convert to noinherit");
            return;
        }

        if (!CanPrivateEdit(target))
        {
            return;
        }

        bool confirmed = await _dialogService.ShowConfirmationAsync(
            $"This will check out the current stream spec and set ParentView to noinherit for {target.Stream}. Continue?",
            "Convert Stream to noinherit");
        if (!confirmed)
        {
            return;
        }

        StreamCommandResult checkout = await _streamService.CheckOutCurrentStreamSpecAsync();
        if (!checkout.Success)
        {
            await _notificationService.NotifyError(checkout.Message, "Convert to noinherit");
            return;
        }

        StreamSpecRecord? spec = await _streamService.GetStreamSpecAsync(target.Stream);
        if (spec is null)
        {
            await _notificationService.NotifyWarning("Could not load checked-out stream spec.", "Convert to noinherit");
            return;
        }

        spec.ParentView = "noinherit";
        SpecSaveResult save = await _streamService.SaveStreamSpecAsync(spec);
        if (!save.Success)
        {
            await _notificationService.NotifyError(save.Message, "Convert to noinherit");
            return;
        }

        await _notificationService.NotifySuccess("Stream converted to noinherit.", "Convert to noinherit");
        await Refresh();
    }

    [ReactiveCommand]
    private async Task WorkInStream(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is null)
        {
            await _notificationService.NotifyWarning("Select a stream first.", "Work in Stream");
            return;
        }

        bool ok = await _streamWorkspaceService.WorkInStreamAsync(target);
        if (ok)
        {
            await Refresh();
        }
    }

    [ReactiveCommand]
    private async Task NewWorkspaceForStream(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is null)
        {
            await _notificationService.NotifyWarning("Select a stream first.", "New Workspace");
            return;
        }

        bool ok = await _streamWorkspaceService.CreateWorkspaceForStreamAsync(target);
        if (ok)
        {
            await Refresh();
        }
    }

    [ReactiveCommand]
    private async Task ShowInDepotTree(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is null || string.IsNullOrWhiteSpace(target.Stream))
        {
            await _notificationService.NotifyWarning("Select a stream first.", "Show in Depot Tree");
            return;
        }

        await _toolNavigationService.ShowInNavigatorAsync(target.Stream);
    }

    [ReactiveCommand]
    private void ShowInStreamGraph(StreamRecord? stream)
    {
        StreamRecord? target = stream ?? SelectedStream;
        if (target is not null)
        {
            SetSelectedStream(target);
        }

        ViewMode = StreamsViewMode.Graph;
        BuildGraphNodes(target);
    }

    private bool CanPrivateEdit(StreamRecord target)
    {
        if (target.Type.Contains("task", StringComparison.OrdinalIgnoreCase))
        {
            _ = _notificationService.NotifyWarning("Task streams cannot be privately edited.", "Stream Spec");
            return false;
        }

        string clientStream = _appState.UserInfo.ClientStream ?? string.Empty;
        if (!string.Equals(clientStream, target.Stream, StringComparison.OrdinalIgnoreCase))
        {
            _ = _notificationService.NotifyWarning(
                $"Current workspace stream is '{clientStream}'. Switch to '{target.Stream}' before private stream spec actions.",
                "Stream Spec");
            return false;
        }

        return true;
    }

    public StreamQuery BuildQuery()
    {
        return new StreamQuery
        {
            PathSpec = BuildPathSpec(),
            IncludeDeleted = ShowDeleted,
            IncludeUnloadedTaskStreams = ShowUnloadedTaskStreams,
            MaxResults = MaxResults,
            Filter = BuildServerFilter(),
            Fields = "Stream,Parent,Type,Name,Owner,Options,Update,Access,ParentView"
        };
    }

    public void ResetForConnectionChange()
    {
        _hasLoaded = false;
        AllStreams.Clear();
        DisplayableStreams.Clear();
        StreamRoots.Clear();
        GraphNodes.Clear();
        GraphEdges.Clear();
        SelectedGraphNode = null;
        SelectedStreamHintText = "Select a stream to query merge/copy hints.";
        SelectedStream = null;
        _appState.ActiveStreamRecord = null;
        _appState.ActiveStreamPath = null;
    }

    public async Task OnConnectionChangedAsync(bool reloadIfVisible = true)
    {
        ResetForConnectionChange();
        if (reloadIfVisible && (IsActive || IsSelected))
        {
            await Refresh();
        }
    }

    private FlatTreeDataGridSource<StreamRecord> BuildListSource()
    {
        return new FlatTreeDataGridSource<StreamRecord>(DisplayableStreams)
        {
            Columns =
            {
                new TemplateColumn<StreamRecord>(
                    string.Empty,
                    new FuncDataTemplate<StreamRecord>((record, _) =>
                    {
                        if (record?.IsCurrentWorkspaceStream != true)
                        {
                            return null;
                        }

                        var icon = new Optris.Icons.Avalonia.Icon
                        {
                            Value = ThemeResourceResolver.ResolveIcon(AppIconKeys.StatusApproved),
                            Foreground = ThemeResourceResolver.ResolveBrush("AppBrush.Success", new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.85)),
                            FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeH6, 14)
                        };
                        icon.Classes.Add("Success");
                        return icon;
                    }),
                    width: new GridLength(32)),
                new TextColumn<StreamRecord, string>("Stream", x => x.Stream, width: new GridLength(2, GridUnitType.Star)),
                new TextColumn<StreamRecord, string>("Type", x => x.Type, width: new GridLength(120)),
                new TextColumn<StreamRecord, string>("Parent", x => x.Parent, width: new GridLength(2, GridUnitType.Star)),
                new TextColumn<StreamRecord, string>("Owner", x => x.Owner, width: new GridLength(140)),
                new TextColumn<StreamRecord, string>("Name", x => x.Name, width: new GridLength(2, GridUnitType.Star)),
            }
        };
    }

    private HierarchicalTreeDataGridSource<StreamTreeItemViewModel> BuildTreeSource()
    {
        return new HierarchicalTreeDataGridSource<StreamTreeItemViewModel>(StreamRoots)
        {
            Columns =
            {
                new TemplateColumn<StreamTreeItemViewModel>(
                    string.Empty,
                    new FuncDataTemplate<StreamTreeItemViewModel>((item, _) =>
                    {
                        if (item?.Record.IsCurrentWorkspaceStream != true)
                        {
                            return null;
                        }

                        var icon = new Optris.Icons.Avalonia.Icon
                        {
                            Value = ThemeResourceResolver.ResolveIcon(AppIconKeys.StatusApproved),
                            Foreground = ThemeResourceResolver.ResolveBrush("AppBrush.Success", new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.85)),
                            FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeH6, 14)
                        };
                        icon.Classes.Add("Success");
                        return icon;
                    }),
                    width: new GridLength(32)),
                new HierarchicalExpanderColumn<StreamTreeItemViewModel>(
                    new TextColumn<StreamTreeItemViewModel, string>("Stream", x => x.Stream, width: new GridLength(2, GridUnitType.Star)),
                    x => x.Children,
                    x => x.HasChildren,
                    x => x.IsExpanded),
                new TextColumn<StreamTreeItemViewModel, string>("Type", x => x.Type, width: new GridLength(120)),
                new TextColumn<StreamTreeItemViewModel, string>("Owner", x => x.Owner, width: new GridLength(140)),
                new TextColumn<StreamTreeItemViewModel, string>("Name", x => x.Name, width: new GridLength(2, GridUnitType.Star)),
            }
        };
    }

    private void RefreshDisplay()
    {
        DisplayableStreams.Clear();
        DisplayableStreams.AddRange(AllStreams.Where(PassesClientFilters));
        RebuildTree();
        SynchronizeListAndTreeSelection();
        if (IsGraphMode)
        {
            BuildGraphNodes(SelectedStream);
        }
        ResultTotals = IsGraphMode
            ? $"{GraphNodes.Count} / {AllStreams.Count}"
            : $"{(IsTreeMode ? StreamRoots.Count : DisplayableStreams.Count)} / {AllStreams.Count}";
    }

    private void RebuildTree()
    {
        StreamRoots.Clear();
        var nodes = DisplayableStreams.ToDictionary(
            stream => stream.Stream,
            stream => new StreamTreeItemViewModel(stream),
            StringComparer.OrdinalIgnoreCase);

        foreach (StreamTreeItemViewModel node in nodes.Values.OrderBy(x => x.Stream, StringComparer.OrdinalIgnoreCase))
        {
            string parent = node.Parent;
            if (!string.IsNullOrWhiteSpace(parent)
                && !string.Equals(parent, "none", StringComparison.OrdinalIgnoreCase)
                && nodes.TryGetValue(parent, out StreamTreeItemViewModel? parentNode))
            {
                parentNode.Children.Add(node);
                continue;
            }

            StreamRoots.Add(node);
        }
    }

    private bool PassesClientFilters(StreamRecord stream)
    {
        return Contains(stream.Owner, OwnerFilter)
               && Contains(stream.Type, TypeFilter)
               && Contains(stream.Parent, ParentFilter)
               && Contains(stream.Stream, TextFilter, stream.Name, stream.Parent, stream.Owner, stream.Type)
               && Contains(stream.Stream, MainlineFilter);
    }

    private static bool Contains(string value, string filter)
    {
        return string.IsNullOrWhiteSpace(filter)
               || (value ?? string.Empty).Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Contains(string value, string filter, params string[] additionalValues)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        if ((value ?? string.Empty).Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return additionalValues.Any(candidate => (candidate ?? string.Empty).Contains(filter, StringComparison.OrdinalIgnoreCase));
    }

    private string BuildPathSpec()
    {
        string depot = DepotFilter.Trim().Trim('/');
        return string.IsNullOrWhiteSpace(depot) ? "//..." : $"//{depot}/...";
    }

    private string? BuildServerFilter()
    {
        var clauses = new List<string>();
        AddEqualsFilter(clauses, "Owner", OwnerFilter);
        AddEqualsFilter(clauses, "Type", TypeFilter);
        AddEqualsFilter(clauses, "Parent", ParentFilter);
        return clauses.Count == 0 ? null : string.Join(" & ", clauses);
    }

    private static void AddEqualsFilter(List<string> clauses, string fieldName, string value)
    {
        string trimmed = value.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Contains('*', StringComparison.Ordinal))
        {
            return;
        }

        clauses.Add($"{fieldName}={trimmed}");
    }

    private void OnListSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<StreamRecord> args)
    {
        if (_isSynchronizingSelection)
        {
            return;
        }

        SetSelectedStream(ListSource.RowSelection?.SelectedItem);
    }

    private void OnTreeSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<StreamTreeItemViewModel> args)
    {
        if (_isSynchronizingSelection)
        {
            return;
        }

        SetSelectedStream(TreeSource.RowSelection?.SelectedItem?.Record);
    }

    private void SetSelectedStream(StreamRecord? stream)
    {
        SelectedStream = stream;
        CanWorkInSelectedStream = stream is not null && !stream.IsCurrentWorkspaceStream;
        _appState.ActiveStreamRecord = stream;
        _appState.ActiveStreamPath = stream?.Stream;
        SynchronizeListAndTreeSelection();
        if (IsGraphMode)
        {
            BuildGraphNodes(stream);
        }
    }

    /// <summary>
    /// Selects the graph node that should receive context menu commands.
    /// </summary>
    public void SelectGraphNodeForContextMenu(StreamGraphNodeViewModel node)
    {
        SelectedGraphNode = node;
    }

    private void ApplyGraphSelection(StreamGraphNodeViewModel? node)
    {
        for (int i = 0; i < GraphNodes.Count; i++)
        {
            StreamGraphNodeViewModel graphNode = GraphNodes[i];
            bool related = node == null || graphNode == node || IsGraphNodeRelated(graphNode, node);
            graphNode.Opacity = node == null || related ? 1d : 0.25d;
        }

        for (int i = 0; i < GraphEdges.Count; i++)
        {
            StreamGraphEdgeViewModel edge = GraphEdges[i];
            edge.SetHighlightState(node != null && edge.IsRelatedTo(node), node != null);
        }

        if (node != null && !ReferenceEquals(SelectedStream, node.Stream))
        {
            SelectedStream = node.Stream;
            CanWorkInSelectedStream = !node.Stream.IsCurrentWorkspaceStream;
            _appState.ActiveStreamRecord = node.Stream;
            _appState.ActiveStreamPath = node.Stream.Stream;
            SynchronizeListAndTreeSelection();
        }
    }

    private void SynchronizeListAndTreeSelection()
    {
        if (_isSynchronizingSelection)
        {
            return;
        }

        _isSynchronizingSelection = true;
        try
        {
            SynchronizeListSelection();
            SynchronizeTreeSelection();
        }
        finally
        {
            _isSynchronizingSelection = false;
        }
    }

    private void SynchronizeListSelection()
    {
        ITreeSelectionModel? selection = ListSource.RowSelection;
        if (selection is null)
        {
            return;
        }

        selection.BeginBatchUpdate();
        try
        {
            selection.Clear();
            if (SelectedStream is null)
            {
                return;
            }

            for (int i = 0; i < DisplayableStreams.Count; i++)
            {
                if (string.Equals(DisplayableStreams[i].Stream, SelectedStream.Stream, StringComparison.OrdinalIgnoreCase))
                {
                    selection.Select(new IndexPath(i));
                    break;
                }
            }
        }
        finally
        {
            selection.EndBatchUpdate();
        }
    }

    private void SynchronizeTreeSelection()
    {
        ITreeSelectionModel? selection = TreeSource.RowSelection;
        if (selection is null)
        {
            return;
        }

        selection.BeginBatchUpdate();
        try
        {
            selection.Clear();
            if (SelectedStream is null)
            {
                return;
            }

            IndexPath? path = FindTreePathForSelectedStream(StreamRoots, SelectedStream.Stream, null);
            if (path.HasValue)
            {
                selection.Select(path.Value);
            }
        }
        finally
        {
            selection.EndBatchUpdate();
        }
    }

    private static IndexPath? FindTreePathForSelectedStream(
        ObservableCollection<StreamTreeItemViewModel> items,
        string streamPath,
        IndexPath? parentPath)
    {
        for (int i = 0; i < items.Count; i++)
        {
            StreamTreeItemViewModel item = items[i];
            IndexPath currentPath = parentPath is null
                ? new IndexPath(i)
                : new IndexPath(parentPath.Append(i));

            if (string.Equals(item.Stream, streamPath, StringComparison.OrdinalIgnoreCase))
            {
                return currentPath;
            }

            if (item.Children.Count > 0)
            {
                IndexPath? childPath = FindTreePathForSelectedStream(item.Children, streamPath, currentPath);
                if (childPath is not null)
                {
                    return childPath;
                }
            }
        }

        return null;
    }

    private bool IsGraphNodeRelated(StreamGraphNodeViewModel graphNode, StreamGraphNodeViewModel selected)
    {
        for (int i = 0; i < GraphEdges.Count; i++)
        {
            StreamGraphEdgeViewModel edge = GraphEdges[i];
            if ((edge.ParentNode == selected && edge.ChildNode == graphNode)
                || (edge.ChildNode == selected && edge.ParentNode == graphNode))
            {
                return true;
            }
        }

        return false;
    }

    private void BuildGraphNodes(StreamRecord? focus)
    {
        GraphEdges.Clear();
        GraphNodes.Clear();
        StreamLaneGraphModel.Edges.Clear();
        StreamLaneGraphModel.Nodes.Clear();
        StreamLaneGraphModel.Lanes.Clear();
        SelectedLaneNode = null;
        IReadOnlyList<StreamRecord> source = DisplayableStreams;
        if (source.Count == 0)
        {
            return;
        }

        HashSet<string>? context = null;
        if (focus is not null && !DisplayableStreams.Any(s => string.Equals(s.Stream, focus.Stream, StringComparison.OrdinalIgnoreCase)))
        {
            context = BuildFocusContext(focus.Stream);
        }

        IReadOnlyList<StreamRecord> graphStreams = context is null
            ? source
            : AllStreams.Where(s => context.Contains(s.Stream)).ToList();

        IReadOnlyDictionary<string, StreamGraphLayoutPosition> layout =
            _streamGraphLayoutService.ComputeLayout(graphStreams, focus?.Stream);
        var nodesByPath = new Dictionary<string, StreamGraphNodeViewModel>(StringComparer.OrdinalIgnoreCase);

        foreach (StreamRecord stream in graphStreams.OrderBy(s => s.Stream, StringComparer.OrdinalIgnoreCase))
        {
            if (layout.TryGetValue(stream.Stream, out StreamGraphLayoutPosition pos))
            {
                bool isContextOnly = !DisplayableStreams.Any(s => string.Equals(s.Stream, stream.Stream, StringComparison.OrdinalIgnoreCase));
                var node = new StreamGraphNodeViewModel(stream, pos.X, pos.Y, pos.Depth, pos.Band, isContextOnly);
                node.Width = GraphNodeWidth;
                GraphNodes.Add(node);
                nodesByPath[stream.Stream] = node;
                if (focus is not null && string.Equals(stream.Stream, focus.Stream, StringComparison.OrdinalIgnoreCase))
                {
                    SelectedGraphNode = node;
                }
            }
        }

        IReadOnlyList<StreamGraphEdge> edges = _streamGraphLayoutService.BuildEdges(graphStreams);
        for (int i = 0; i < edges.Count; i++)
        {
            StreamGraphEdge edge = edges[i];
            if (nodesByPath.TryGetValue(edge.ParentStream, out StreamGraphNodeViewModel? parentNode)
                && nodesByPath.TryGetValue(edge.ChildStream, out StreamGraphNodeViewModel? childNode))
            {
                GraphEdges.Add(new StreamGraphEdgeViewModel(edge, parentNode, childNode));
            }
        }

        if (focus is null)
        {
            SelectedGraphNode = GraphNodes.FirstOrDefault();
        }
        else if (SelectedGraphNode is null || !string.Equals(SelectedGraphNode.Path, focus.Stream, StringComparison.OrdinalIgnoreCase))
        {
            SelectedGraphNode = GraphNodes.FirstOrDefault(node => string.Equals(node.Path, focus.Stream, StringComparison.OrdinalIgnoreCase));
        }

        ApplyGraphSelection(SelectedGraphNode);
        RebuildStreamLaneGraphProjection();
        SyncSelectedLaneNode(SelectedGraphNode);
        ResultTotals = $"{GraphNodes.Count} / {AllStreams.Count}";
    }

    private void RebuildStreamLaneGraphProjection()
    {
        Stopwatch watch = Stopwatch.StartNew();
        StreamLaneGraphModel.Edges.Clear();
        StreamLaneGraphModel.Nodes.Clear();
        StreamLaneGraphModel.Lanes.Clear();

        if (GraphNodes.Count == 0)
        {
            StreamLaneGraphModel.ColumnAxis = new DiscreteColumnAxis<int>([]);
            LaneGraphDiagnostics.Information(
                "StreamsLaneGraphProjection GraphNodes=0 GraphEdges={GraphEdgeCount} Lanes=0 LaneNodes=0 LaneEdges=0 Columns=0 ElapsedMs={ElapsedMs:F3}",
                GraphEdges.Count,
                watch.Elapsed.TotalMilliseconds);
            return;
        }

        List<int> depths = GraphNodes
            .Select(node => node.Depth)
            .Distinct()
            .OrderBy(depth => depth)
            .ToList();
        var columnAxis = new DiscreteColumnAxis<int>(
            depths,
            columnWidth: Math.Clamp(GraphNodeWidth, 200d, 360d),
            labelSelector: depth => depth == 0 ? "Root" : $"Depth {depth}",
            minColumnWidth: 160d,
            maxColumnWidth: 420d);
        StreamLaneGraphModel.ColumnAxis = columnAxis;

        List<IGrouping<double, StreamGraphNodeViewModel>> laneGroups = GraphNodes
            .GroupBy(node => Math.Round(node.Location.Y, 1))
            .OrderBy(group => group.Key)
            .ToList();
        for (int i = 0; i < laneGroups.Count; i++)
        {
            IGrouping<double, StreamGraphNodeViewModel> group = laneGroups[i];
            StreamGraphNodeViewModel firstNode = group
                .OrderBy(node => node.Path, StringComparer.OrdinalIgnoreCase)
                .First();
            StreamLaneGraphModel.Lanes.Add(new Lane(
                group.Key,
                new StreamLaneGraphLaneContent(GetLaneTitle(firstNode), GetStreamBrush(firstNode))));
        }

        var laneNodesByStream = new Dictionary<string, LaneNode>(GraphNodes.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < GraphNodes.Count; i++)
        {
            StreamGraphNodeViewModel graphNode = GraphNodes[i];
            if (!columnAxis.TryGetIndex(graphNode.Depth, out int columnIndex))
            {
                continue;
            }

            double laneKey = Math.Round(graphNode.Location.Y, 1);
            var laneNode = new LaneNode(
                laneKey,
                columnIndex,
                content: new StreamLaneGraphNodeContent(
                    graphNode,
                    graphNode.Name,
                    graphNode.Type,
                    GetStreamBrush(graphNode),
                    graphNode.Opacity,
                    graphNode.IsCurrentWorkspaceStream,
                    graphNode.IsContextOnly,
                    $"{graphNode.Path}\n{graphNode.Type}\nParent: {graphNode.Parent}"));
            StreamLaneGraphModel.Nodes.Add(laneNode);
            laneNodesByStream[graphNode.Path] = laneNode;
        }

        for (int i = 0; i < GraphEdges.Count; i++)
        {
            StreamGraphEdgeViewModel graphEdge = GraphEdges[i];
            if (!laneNodesByStream.TryGetValue(graphEdge.ParentNode.Path, out LaneNode? parentNode)
                || !laneNodesByStream.TryGetValue(graphEdge.ChildNode.Path, out LaneNode? childNode))
            {
                continue;
            }

            StreamLaneGraphModel.Edges.Add(new LaneEdge(parentNode, childNode, graphEdge)
            {
                Brush = Brush.Parse(graphEdge.Stroke),
                Thickness = graphEdge.StrokeThickness,
                Opacity = graphEdge.Opacity
            });
        }

        LaneGraphDiagnostics.Information(
            "StreamsLaneGraphProjection GraphNodes={GraphNodeCount} GraphEdges={GraphEdgeCount} Lanes={LaneCount} LaneNodes={LaneNodeCount} LaneEdges={LaneEdgeCount} Columns={ColumnCount} ElapsedMs={ElapsedMs:F3}",
            GraphNodes.Count,
            GraphEdges.Count,
            StreamLaneGraphModel.Lanes.Count,
            StreamLaneGraphModel.Nodes.Count,
            StreamLaneGraphModel.Edges.Count,
            StreamLaneGraphModel.ColumnAxis?.ColumnCount ?? 0,
            watch.Elapsed.TotalMilliseconds);
    }

    private void SyncSelectedLaneNode(StreamGraphNodeViewModel? selectedNode)
    {
        if (selectedNode == null)
        {
            SelectedLaneNode = null;
            return;
        }

        for (int i = 0; i < StreamLaneGraphModel.Nodes.Count; i++)
        {
            LaneNode laneNode = StreamLaneGraphModel.Nodes[i];
            if (laneNode.Content is StreamLaneGraphNodeContent content
                && ReferenceEquals(content.Node, selectedNode))
            {
                SelectedLaneNode = laneNode;
                return;
            }
        }
    }

    private static string GetLaneTitle(StreamGraphNodeViewModel node)
    {
        if (node.IsMainline)
        {
            return "Mainline";
        }

        if (node.IsRelease)
        {
            return "Release";
        }

        if (node.IsDevelopment)
        {
            return "Development";
        }

        if (node.IsTask)
        {
            return "Task";
        }

        if (node.IsVirtual)
        {
            return "Virtual";
        }

        if (node.IsUserStream)
        {
            return "User";
        }

        return "Stream";
    }

    private static IBrush GetStreamBrush(StreamGraphNodeViewModel node)
    {
        if (node.IsCurrentWorkspaceStream)
        {
            return ThemeResourceResolver.ResolveBrush(AppBrushKeys.Warning, Brushes.Goldenrod);
        }

        if (node.IsRelease)
        {
            return ThemeResourceResolver.ResolveBrush(AppBrushKeys.Warning, Brushes.Orange);
        }

        if (node.IsDevelopment)
        {
            return ThemeResourceResolver.ResolveBrush(AppBrushKeys.Info, Brushes.SteelBlue);
        }

        if (node.IsTask)
        {
            return ThemeResourceResolver.ResolveBrush(AppBrushKeys.Success, Brushes.SeaGreen);
        }

        if (node.IsVirtual)
        {
            return ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSubtle, Brushes.Gray);
        }

        return ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue);
    }

    private async Task LoadSelectedStreamHintsAsync(StreamRecord? stream)
    {
        int version = Interlocked.Increment(ref _hintLoadVersion);
        if (stream is null || string.IsNullOrWhiteSpace(stream.Stream))
        {
            SelectedStreamHintText = "Select a stream to query merge/copy hints.";
            return;
        }

        if (string.IsNullOrWhiteSpace(stream.Parent) || string.Equals(stream.Parent, "none", StringComparison.OrdinalIgnoreCase))
        {
            SelectedStreamHintText = "Mainline stream has no parent integration hints.";
            return;
        }

        try
        {
            IsLoadingStreamHints = true;
            IstatRecord? status = await _streamService.GetIntegrationStatusAsync(
                stream.Stream,
                StreamGraphHintScope.FilesAndSpec);
            if (version != Volatile.Read(ref _hintLoadVersion))
            {
                return;
            }

            SelectedStreamHintText = status is null
                ? "No merge/copy hint status returned."
                : BuildHintText(status);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load stream graph hint status for {Stream}", stream.Stream);
            if (version == Volatile.Read(ref _hintLoadVersion))
            {
                SelectedStreamHintText = "Failed to load merge/copy hints.";
            }
        }
        finally
        {
            if (version == Volatile.Read(ref _hintLoadVersion))
            {
                IsLoadingStreamHints = false;
            }
        }
    }

    private static string BuildHintText(IstatRecord status)
    {
        var actions = new List<string>();
        if (status.CanMergeFromParent)
        {
            actions.Add("merge down available");
        }

        if (status.CanCopyFromParent)
        {
            actions.Add("copy down available");
        }

        if (status.CanMergeToParent)
        {
            actions.Add("merge up available");
        }

        if (status.CanCopyToParent)
        {
            actions.Add("copy up available");
        }

        if (status.ResolveStatus is not null)
        {
            actions.Add("resolve needed");
        }

        return actions.Count == 0
            ? "No pending merge/copy action reported."
            : string.Join(", ", actions);
    }

    private HashSet<string> BuildFocusContext(string focusStream)
    {
        Dictionary<string, StreamRecord> byPath = AllStreams.ToDictionary(s => s.Stream, StringComparer.OrdinalIgnoreCase);
        var context = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!byPath.TryGetValue(focusStream, out StreamRecord? focus))
        {
            return context;
        }

        context.Add(focus.Stream);
        string parent = focus.Parent;
        while (!string.IsNullOrWhiteSpace(parent)
               && !string.Equals(parent, "none", StringComparison.OrdinalIgnoreCase)
               && byPath.TryGetValue(parent, out StreamRecord? parentRecord))
        {
            if (!context.Add(parentRecord.Stream))
            {
                break;
            }

            parent = parentRecord.Parent;
        }

        foreach (StreamRecord stream in AllStreams)
        {
            if (string.Equals(stream.Parent, focus.Stream, StringComparison.OrdinalIgnoreCase))
            {
                context.Add(stream.Stream);
            }
        }

        return context;
    }

    private SelectionListOption ResolveViewModeOption(StreamsViewMode mode)
    {
        return ViewModeOptions.First(option => option.Value is StreamsViewMode candidate && candidate == mode);
    }
}
