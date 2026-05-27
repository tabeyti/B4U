using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using B4U.Common;
using B4U.Configuration;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels.Dialogs;
using B4U.Views.Dialogs;
using Ursa.Controls;
using DynamicData;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools.Streams;

public partial class StreamsToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly IStreamService _streamService;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly ConnectionManager _connectionManager;
    private readonly AppState _appState;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private bool _hasLoaded;

    public ObservableCollection<StreamRecord> AllStreams { get; } = [];
    public ObservableCollection<StreamRecord> DisplayableStreams { get; } = [];
    public ObservableCollection<StreamTreeItemViewModel> StreamRoots { get; } = [];

    public FlatTreeDataGridSource<StreamRecord> ListSource { get; }
    public HierarchicalTreeDataGridSource<StreamTreeItemViewModel> TreeSource { get; }

    [Reactive] private object? _currentSource;
    [Reactive] private StreamRecord? _selectedStream;
    [Reactive] private bool _isTreeMode;
    [Reactive] private string _depotFilter = string.Empty;
    [Reactive] private string _mainlineFilter = string.Empty;
    [Reactive] private string _ownerFilter = string.Empty;
    [Reactive] private string _typeFilter = string.Empty;
    [Reactive] private string _parentFilter = string.Empty;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private bool _showDeleted;
    [Reactive] private bool _showUnloadedTaskStreams;
    [Reactive] private int _maxResults = 1000;
    [Reactive] private string _resultTotals = string.Empty;

    public StreamsToolViewModel(
        ILogger logger,
        IStreamService streamService,
        INotificationService notificationService,
        IDialogService dialogService,
        ConnectionManager connectionManager,
        AppState appState,
        UserSettings userSettings)
    {
        _logger = logger;
        _streamService = streamService;
        _notificationService = notificationService;
        _dialogService = dialogService;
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

        this.WhenAnyValue(
                vm => vm.IsTreeMode,
                vm => vm.DisplayableStreams.Count,
                vm => vm.AllStreams.Count,
                (treeMode, displayable, total) => $"{(treeMode ? StreamRoots.Count : displayable)} / {total}")
            .BindTo(this, vm => vm.ResultTotals);

        this.WhenAnyValue(vm => vm.IsTreeMode)
            .Subscribe(treeMode => CurrentSource = treeMode ? TreeSource : ListSource);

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
    private void ToggleTreeMode()
    {
        IsTreeMode = !IsTreeMode;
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

            var viewModel = new StreamSpecDialogViewModel(_logger, _notificationService, spec, isReadOnly: true);
            await _dialogService.ShowModalAsync<StreamSpecDialogView, StreamSpecDialogViewModel>(
                viewModel,
                new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = true,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show stream spec dialog");
            await _notificationService.NotifyError(ex, "Failed to show stream spec");
        }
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
        ListSource.RowSelection?.Clear();
        TreeSource.RowSelection?.Clear();
        DisplayableStreams.Clear();
        DisplayableStreams.AddRange(AllStreams.Where(PassesClientFilters));
        RebuildTree();
        ResultTotals = $"{(IsTreeMode ? StreamRoots.Count : DisplayableStreams.Count)} / {AllStreams.Count}";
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
        SetSelectedStream(ListSource.RowSelection?.SelectedItem);
    }

    private void OnTreeSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<StreamTreeItemViewModel> args)
    {
        SetSelectedStream(TreeSource.RowSelection?.SelectedItem?.Record);
    }

    private void SetSelectedStream(StreamRecord? stream)
    {
        SelectedStream = stream;
        _appState.ActiveStreamRecord = stream;
        _appState.ActiveStreamPath = stream?.Stream;
    }
}
