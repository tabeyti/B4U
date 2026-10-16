using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Threading;
using B4U.Common;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Tools;

public enum HistoryViewMode
{
    Changelist,
    FileHistory
}

public partial class HistoryToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly UserSettings _userSettings;
    private readonly IDialogService _dialogService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly ISyncWorkflowService _syncWorkflowService;
    private readonly IUndoWorkflowService _undoWorkflowService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    
    private FStatRecord? _pendingFileRecord;
    private bool _hasLoadedUsers;
    private bool _usesExternalChangelistSource;
    private int _historyLoadVersion;
    private Func<Task<IReadOnlyList<ChangeRecord>>>? _changelistHistoryLoader;
    private readonly ObservableCollection<ChangeRecord> _changelistRecords = [];

    [Reactive] private bool _bindToSubmittedInstance;
    [Reactive] private int _maxResults = HistoryToolSettings.DefaultMaxResults;
    [Reactive] private string _descriptionFilter = string.Empty;
    [Reactive] private string _userFilter = string.Empty;
    [Reactive] private string _resultTotals = string.Empty;
    [Reactive] private HistoryViewMode _viewMode = HistoryViewMode.Changelist;
    [Reactive] private string _currentFilePath = string.Empty;
    
    public ObservableCollection<HistoryTreeRowViewModel> AllHistoryItems { get; } = [];
    public ObservableCollection<HistoryTreeRowViewModel> HistoryItems { get; } = [];
    public ObservableCollection<FileHistoryRowViewModel> AllFileHistoryItems { get; } = [];
    public ObservableCollection<FileHistoryRowViewModel> FileHistoryItems { get; } = [];
    public ObservableCollection<string> UserSuggestions { get; } = [];
    public FlatTreeDataGridSource<HistoryTreeRowViewModel> HistorySource { get; }
    public FlatTreeDataGridSource<FileHistoryRowViewModel> FileHistorySource { get; }
    public override bool HasToolSettings => true;

    public AppState AppState { get; }
    public int EffectiveMaxResults => ClampResultLimit(MaxResults);

    private readonly IClipboardService _clipboardService;
    internal Func<FStatRecord, Task>? LoadHistoryOverride { get; set; }

    public HistoryToolViewModel(
        ILogger logger,
        PerforceService perforceService,
        AppState appState,
        UserSettings userSettings,
        IDialogService dialogService,
        IClipboardService clipboardService,
        IToolNavigationService toolNavigationService,
        ISyncWorkflowService syncWorkflowService,
        IUndoWorkflowService undoWorkflowService,
        IDiffCoordinatorService diffCoordinatorService)
    {
        _logger = logger;
        _perforceService = perforceService;
        AppState = appState;
        _userSettings = userSettings;
        _dialogService = dialogService;
        _clipboardService = clipboardService;
        _toolNavigationService = toolNavigationService;
        _syncWorkflowService = syncWorkflowService;
        _undoWorkflowService = undoWorkflowService;
        _diffCoordinatorService = diffCoordinatorService;
        IconKey = AppIconKeys.ToolHistory;
        Id = Title = "History";

        HistoryToolSettings settings = _userSettings.HistoryTool ?? new HistoryToolSettings();
        _userSettings.HistoryTool = settings;
        BindToSubmittedInstance = settings.BindToSubmittedInstance;
        MaxResults = ClampResultLimit(settings.MaxResults);

        HistorySource = new FlatTreeDataGridSource<HistoryTreeRowViewModel>(HistoryItems)
        {
            Columns =
            {
                new TemplateColumn<HistoryTreeRowViewModel>(
                    "Change",
                    "ChangeCell",
                    width: new GridLength(105),
                    options: new TemplateColumnOptions<HistoryTreeRowViewModel>
                    {
                        CompareAscending = (x, y) => CompareChanges(x?.Change, y?.Change),
                        CompareDescending = (x, y) => CompareChanges(y?.Change, x?.Change)
                    }),
                new TemplateColumn<HistoryTreeRowViewModel>(
                    "Submitted",
                    "SubmittedCell",
                    width: new GridLength(130),
                    options: new TemplateColumnOptions<HistoryTreeRowViewModel>
                    {
                        CompareAscending = (x, y) => (x?.DateTime ?? DateTime.MinValue).CompareTo(y?.DateTime ?? DateTime.MinValue),
                        CompareDescending = (x, y) => (y?.DateTime ?? DateTime.MinValue).CompareTo(x?.DateTime ?? DateTime.MinValue)
                    }),
                new TextColumn<HistoryTreeRowViewModel, string>(
                    "User",
                    x => x.User,
                    width: new GridLength(1.25, GridUnitType.Star),
                    options: new TextColumnOptions<HistoryTreeRowViewModel>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.User, y?.User),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.User, x?.User)
                    }),
                new TemplateColumn<HistoryTreeRowViewModel>(
                    "Description",
                    "DescriptionCell",
                    width: new GridLength(4, GridUnitType.Star),
                    options: new TemplateColumnOptions<HistoryTreeRowViewModel>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Description, y?.Description),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Description, x?.Description)
                    })
            }
        };
        HistorySource.RowSelection!.SingleSelect = false;
        HistorySource.RowSelection.SelectionChanged += OnHistorySelectionChanged;

        FileHistorySource = new FlatTreeDataGridSource<FileHistoryRowViewModel>(FileHistoryItems)
        {
            Columns =
            {
                new TextColumn<FileHistoryRowViewModel, long>(
                    "Rev",
                    x => x.Revision,
                    width: new GridLength(60),
                    options: new TextColumnOptions<FileHistoryRowViewModel>
                    {
                        CompareAscending = (x, y) => (x?.Revision ?? 0).CompareTo(y?.Revision ?? 0),
                        CompareDescending = (x, y) => (y?.Revision ?? 0).CompareTo(x?.Revision ?? 0)
                    }),
                new TemplateColumn<FileHistoryRowViewModel>(
                    "Change",
                    "FileChangeCell",
                    width: new GridLength(105),
                    options: new TemplateColumnOptions<FileHistoryRowViewModel>
                    {
                        CompareAscending = (x, y) => (x?.Change ?? 0).CompareTo(y?.Change ?? 0),
                        CompareDescending = (x, y) => (y?.Change ?? 0).CompareTo(x?.Change ?? 0)
                    }),
                new TemplateColumn<FileHistoryRowViewModel>(
                    "Date",
                    "FileDateCell",
                    width: new GridLength(130),
                    options: new TemplateColumnOptions<FileHistoryRowViewModel>
                    {
                        CompareAscending = (x, y) => (x?.DateTime ?? DateTime.MinValue).CompareTo(y?.DateTime ?? DateTime.MinValue),
                        CompareDescending = (x, y) => (y?.DateTime ?? DateTime.MinValue).CompareTo(x?.DateTime ?? DateTime.MinValue)
                    }),
                new TextColumn<FileHistoryRowViewModel, string>(
                    "User",
                    x => x.User,
                    width: new GridLength(1, GridUnitType.Star),
                    options: new TextColumnOptions<FileHistoryRowViewModel>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.User, y?.User),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.User, x?.User)
                    }),
                new TextColumn<FileHistoryRowViewModel, string>(
                    "Action",
                    x => x.Action,
                    width: new GridLength(80),
                    options: new TextColumnOptions<FileHistoryRowViewModel>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Action, y?.Action),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Action, x?.Action)
                    }),
                new TemplateColumn<FileHistoryRowViewModel>(
                    "Description",
                    "FileDescriptionCell",
                    width: new GridLength(3, GridUnitType.Star),
                    options: new TemplateColumnOptions<FileHistoryRowViewModel>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Description, y?.Description),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Description, x?.Description)
                    })
            }
        };
        FileHistorySource.RowSelection!.SingleSelect = false;

        this.WhenAnyValue(vm => vm.DescriptionFilter, vm => vm.UserFilter)
            .ThrottleOnScheduler(TimeSpan.FromMilliseconds(500), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => ApplyFilters());

        this.WhenAnyValue(
                vm => vm.ViewMode,
                vm => vm.HistoryItems.Count,
                vm => vm.AllHistoryItems.Count,
                vm => vm.FileHistoryItems.Count,
                vm => vm.AllFileHistoryItems.Count,
                (mode, histDisplay, histTotal, fileDisplay, fileTotal) =>
                    mode == HistoryViewMode.Changelist
                        ? $"{histDisplay} / {histTotal}"
                        : $"{fileDisplay} / {fileTotal}")
            .BindTo(this, vm => vm.ResultTotals);

        this.WhenAnyValue(vm => vm.MaxResults)
            .Subscribe(limit =>
            {
                int clamped = ClampResultLimit(limit);
                if (clamped != limit)
                {
                    MaxResults = clamped;
                    return;
                }

                UpdateView();
            });

        // Load recent changes whenever the active file/directory changes
        // Defer loading if tool is not active
        appState.WhenAnyValue(vm => vm.ActiveFileRecord)
            .Where(r => r != null)
            .Subscribe(r =>
            {
                _usesExternalChangelistSource = false;
                _changelistHistoryLoader = null;
                ClearLoadedHistory();
                if (IsActive || IsSelected)
                {
                    _ = LoadHistoryAsync(r!);
                }
                else
                {
                    _pendingFileRecord = r;
                }
            });
        
        // When tool becomes active, load pending data if any
        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (a, s) => a || s)
            .DistinctUntilChanged()
            .Where(isVisible => isVisible)
            .Subscribe(_ =>
            {
                Dispatcher.UIThread.Post(async () =>
                {
                    await EnsureUserSuggestionsLoadedAsync();
                    await RefreshCurrentContextAsync();
                }, DeferredDispatchPriority);
            });

        this.WhenAnyValue(vm => vm.BindToSubmittedInstance)
            .Subscribe(isBound =>
            {
                var rowSelection = HistorySource.RowSelection;
                if (rowSelection == null)
                {
                    return;
                }

                rowSelection.SingleSelect = isBound;
                if (!isBound || rowSelection.SelectedItems is not { Count: > 1 } selectedItems)
                {
                    return;
                }

                HistoryTreeRowViewModel? firstSelected = selectedItems[0];
                if (firstSelected == null)
                {
                    return;
                }
                rowSelection.Clear();

                int index = HistoryItems.IndexOf(firstSelected);
                if (index >= 0)
                {
                    rowSelection.Select(new IndexPath(index));
                }
            });
    }

    private void OnHistorySelectionChanged(object? s, EventArgs e)
    {
        if (s is not TreeDataGridRowSelectionModel<HistoryTreeRowViewModel> source)
        {
            return;
        }

        if (source.SelectedItems is not IReadOnlyList<HistoryTreeRowViewModel> selectedItems
            || selectedItems.Count != 1)
        {
            return;
        }

        var selectedItem = source.SelectedItem;
        if (selectedItem == null)
        {
            return;
        }

        AppState.ActiveChangeRecord = selectedItem.ChangeRecord;
        AppState.ActiveDescribeFile = null;
    }
    
    private async Task LoadHistoryAsync(FStatRecord record)
    {
        int loadVersion = Interlocked.Increment(ref _historyLoadVersion);
        if (record.IsDirectory)
        {
            await LoadChangelistHistoryAsync(record, loadVersion);
        }
        else
        {
            await LoadFileHistoryAsync(record, loadVersion);
        }
    }

    private async Task LoadChangelistHistoryAsync(FStatRecord record, int loadVersion)
    {
        try
        {
            IsLoading = true;
            ViewMode = HistoryViewMode.Changelist;
            CurrentFilePath = string.Empty;
            List<string> selectedKeys = CaptureHistorySelectionKeys();

            string path = $"{record.Dir}/...";
            _usesExternalChangelistSource = false;
            _changelistHistoryLoader = () => _perforceService.GetRecentChanges(path, EffectiveMaxResults);
            IReadOnlyList<ChangeRecord> changes = await _changelistHistoryLoader();
            if (!IsCurrentHistoryLoad(record, loadVersion))
            {
                return;
            }

            ReconcileChangelistRecords(changes);
            UpdateView(selectedKeys);
        }
        finally
        {
            if (IsCurrentHistoryLoad(record, loadVersion))
            {
                IsLoading = false;
            }
        }
    }

    private async Task LoadFileHistoryAsync(FStatRecord record, int loadVersion)
    {
        try
        {
            IsLoading = true;
            ViewMode = HistoryViewMode.FileHistory;
            CurrentFilePath = record.DepotFile;
            List<string> selectedKeys = CaptureFileHistorySelectionKeys();

            FileLogRecord? fileLog = await _perforceService.FileLogAsync(record.DepotFile, EffectiveMaxResults);
            if (!IsCurrentHistoryLoad(record, loadVersion))
            {
                return;
            }

            ReconcileFileHistoryItems(fileLog);
            ApplyFileHistoryFilters(selectedKeys);
        }
        finally
        {
            if (IsCurrentHistoryLoad(record, loadVersion))
            {
                IsLoading = false;
            }
        }
    }

    public void UpdateView()
    {
        UpdateView(CaptureHistorySelectionKeys());
    }

    private void UpdateView(IReadOnlyCollection<string> selectedKeys)
    {
        ReconcileHistoryItems(_changelistRecords.Take(EffectiveMaxResults).ToList());
        ApplyFilters(selectedKeys);
    }

    public Task ShowChangelistResultsAsync(
        IReadOnlyList<ChangeRecord> changes,
        Func<Task<IReadOnlyList<ChangeRecord>>>? refreshLoader = null)
    {
        _pendingFileRecord = null;
        _usesExternalChangelistSource = true;
        _changelistHistoryLoader = refreshLoader;
        ViewMode = HistoryViewMode.Changelist;
        CurrentFilePath = string.Empty;

        FileHistorySource.RowSelection?.Clear();
        AllFileHistoryItems.Clear();
        FileHistoryItems.Clear();

        List<string> selectedKeys = CaptureHistorySelectionKeys();
        ReconcileChangelistRecords(changes);
        UpdateView(selectedKeys);
        return Task.CompletedTask;
    }

    public override async Task OpenToolSettings()
    {
        HistoryToolSettings currentSettings = _userSettings.HistoryTool ?? new HistoryToolSettings();
        HistoryToolSettings? result = await _dialogService.ShowHistoryToolSettingsDialogAsync(currentSettings);
        if (result == null)
        {
            return;
        }

        BindToSubmittedInstance = result.BindToSubmittedInstance;
        MaxResults = ClampResultLimit(result.MaxResults);

        PersistSettings();
    }

    [ReactiveCommand]
    private async Task CopyChangelist()
    {
        if (HistorySource.RowSelection?.SelectedItems is { Count: > 0 } selectedItems)
        {
            string changelists = string.Join(" ", selectedItems
                .OfType<HistoryTreeRowViewModel>()
                .Select(r => r.ChangeRecord.Change));
            await _clipboardService.SetTextAsync(changelists);
        }
    }

    [ReactiveCommand]
    private async Task OpenSubmittedChanges()
    {
        if (HistorySource.RowSelection?.SelectedItems is { Count: > 0 } selectedItems)
        {
            if (BindToSubmittedInstance)
            {
                HistoryTreeRowViewModel? firstSelected = selectedItems[0];
                if (firstSelected == null)
                {
                    return;
                }

                await _toolNavigationService.OpenSubmittedChangeAsync(firstSelected.ChangeRecord, bindToSingleInstance: true);
                return;
            }

            foreach (HistoryTreeRowViewModel? row in selectedItems)
            {
                if (row == null)
                {
                    continue;
                }

                await _toolNavigationService.OpenSubmittedChangeAsync(row.ChangeRecord);
            }

            return;
        }

        if (HistorySource.RowSelection?.SelectedItem is HistoryTreeRowViewModel selectedRow)
        {
            await _toolNavigationService.OpenSubmittedChangeAsync(selectedRow.ChangeRecord, bindToSingleInstance: BindToSubmittedInstance);
        }
    }

    [ReactiveCommand]
    private Task OpenSubmittedChange(HistoryTreeRowViewModel? row)
    {
        return row is null
            ? Task.CompletedTask
            : _toolNavigationService.OpenSubmittedChangeAsync(
                row.ChangeRecord,
                bindToSingleInstance: BindToSubmittedInstance);
    }

    private static int CompareChanges(string? left, string? right)
    {
        if (int.TryParse(left, out int leftInt) && int.TryParse(right, out int rightInt))
        {
            return leftInt.CompareTo(rightInt);
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }

    private void ApplyFilters()
    {
        ApplyFilters(CaptureHistorySelectionKeys());
    }

    private void ApplyFilters(IReadOnlyCollection<string> selectedKeys)
    {
        if (ViewMode == HistoryViewMode.FileHistory)
        {
            ApplyFileHistoryFilters(CaptureFileHistorySelectionKeys());
            return;
        }

        string descriptionFilter = DescriptionFilter?.Trim() ?? string.Empty;
        string userFilter = UserFilter?.Trim() ?? string.Empty;

        HistoryItems.Clear();
        foreach (HistoryTreeRowViewModel row in AllHistoryItems)
        {
            if (!string.IsNullOrWhiteSpace(descriptionFilter) &&
                !row.Description.Contains(descriptionFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(userFilter) &&
                !row.User.Contains(userFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            HistoryItems.Add(row);
        }

        RestoreHistorySelection(selectedKeys);
    }

    private void ApplyFileHistoryFilters(IReadOnlyCollection<string> selectedKeys)
    {
        string descriptionFilter = DescriptionFilter?.Trim() ?? string.Empty;
        string userFilter = UserFilter?.Trim() ?? string.Empty;

        FileHistoryItems.Clear();
        foreach (FileHistoryRowViewModel row in AllFileHistoryItems)
        {
            if (!string.IsNullOrWhiteSpace(descriptionFilter) &&
                !row.Description.Contains(descriptionFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(userFilter) &&
                !row.User.Contains(userFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            FileHistoryItems.Add(row);
        }

        RestoreFileHistorySelection(selectedKeys);
    }

    private async Task EnsureUserSuggestionsLoadedAsync()
    {
        if (_hasLoadedUsers)
        {
            return;
        }

        try
        {
            IReadOnlyList<UserRecord> users = await _perforceService.UsersAsync();

            UserSuggestions.Clear();
            foreach (string user in users.Select(u => u.User).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(u => u))
            {
                UserSuggestions.Add(user);
            }

            _hasLoadedUsers = true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load history user suggestions");
        }
    }

    private void PersistSettings()
    {
        HistoryToolSettings settings = _userSettings.HistoryTool ?? new HistoryToolSettings();
        settings.BindToSubmittedInstance = BindToSubmittedInstance;
        settings.MaxResults = EffectiveMaxResults;
        _userSettings.HistoryTool = settings;
        _userSettings.Save();
    }

    private static int ClampResultLimit(int value)
    {
        if (value < HistoryToolSettings.MinMaxResults)
        {
            return HistoryToolSettings.MinMaxResults;
        }

        if (value > HistoryToolSettings.MaxMaxResults)
        {
            return HistoryToolSettings.MaxMaxResults;
        }

        return value;
    }

    public void ResetForConnectionChange()
    {
        Interlocked.Increment(ref _historyLoadVersion);
        _pendingFileRecord = null;
        _hasLoadedUsers = false;
        _usesExternalChangelistSource = false;
        _changelistHistoryLoader = null;
        _changelistRecords.Clear();
        ClearLoadedHistory();
        UserSuggestions.Clear();
        DescriptionFilter = string.Empty;
        UserFilter = string.Empty;
        ViewMode = HistoryViewMode.Changelist;
        CurrentFilePath = string.Empty;
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        await RefreshCurrentContextAsync();
    }

    [ReactiveCommand]
    private async Task GetRevision()
    {
        if (FileHistorySource.RowSelection?.SelectedItem is not FileHistoryRowViewModel selectedRow)
        {
            return;
        }

        await _syncWorkflowService.SyncToRevisionAsync([selectedRow.RevisionSpec]);
    }

    [ReactiveCommand]
    private async Task UndoFileRevision()
    {
        if (FileHistorySource.RowSelection?.SelectedItem is not FileHistoryRowViewModel selectedRow)
        {
            return;
        }

        await _undoWorkflowService.ShowFileUndoDialogAsync(selectedRow);
    }

    [ReactiveCommand]
    private async Task OpenChangeDetails()
    {
        if (FileHistorySource.RowSelection?.SelectedItem is not FileHistoryRowViewModel selectedRow)
        {
            return;
        }

        await _toolNavigationService.OpenSubmittedChangeByIdAsync(selectedRow.Change);
    }

    [ReactiveCommand]
    private async Task DiffAgainstPrevious()
    {
        if (FileHistorySource.RowSelection?.SelectedItem is not FileHistoryRowViewModel selectedRow)
        {
            return;
        }

        if (selectedRow.Revision <= 1)
        {
            return;
        }

        string leftSpec = $"{selectedRow.DepotFile}#{selectedRow.Revision - 1}";
        string rightSpec = selectedRow.RevisionSpec;
        await _diffCoordinatorService.ShowExplicitDiffAsync(leftSpec, rightSpec);
    }

    [ReactiveCommand]
    private Task OpenFileHistoryChange(FileHistoryRowViewModel? row)
    {
        return row is null
            ? Task.CompletedTask
            : _toolNavigationService.OpenSubmittedChangeByIdAsync(row.Change);
    }

    [ReactiveCommand]
    private async Task DiffAgainstWorkspace()
    {
        if (FileHistorySource.RowSelection?.SelectedItem is not FileHistoryRowViewModel selectedRow)
        {
            return;
        }

        await _diffCoordinatorService.ShowWorkspaceDiffAgainstSpecAsync(selectedRow.RevisionSpec);
    }

    [ReactiveCommand]
    private async Task BlameRevision()
    {
        if (FileHistorySource.RowSelection?.SelectedItem is not FileHistoryRowViewModel selectedRow)
        {
            return;
        }

        await _toolNavigationService.ShowBlameAsync(BlameRequest.ForFileSpec(selectedRow.RevisionSpec));
    }

    private async Task RefreshCurrentContextAsync()
    {
        if (_pendingFileRecord != null)
        {
            FStatRecord record = _pendingFileRecord;
            _pendingFileRecord = null;
            await ExecuteLoadHistoryAsync(record);
            return;
        }

        if (_usesExternalChangelistSource && _changelistHistoryLoader != null)
        {
            IReadOnlyList<ChangeRecord> changes = await _changelistHistoryLoader();
            await ShowChangelistResultsAsync(changes, _changelistHistoryLoader);
            return;
        }

        FStatRecord? recordFromAppState = AppState.ActiveFileRecord;
        if (recordFromAppState == null)
        {
            return;
        }

        await ExecuteLoadHistoryAsync(recordFromAppState);
    }

    private Task ExecuteLoadHistoryAsync(FStatRecord record)
    {
        return LoadHistoryOverride?.Invoke(record) ?? LoadHistoryAsync(record);
    }

    private bool IsCurrentHistoryLoad(FStatRecord record, int loadVersion)
    {
        return loadVersion == Volatile.Read(ref _historyLoadVersion)
            && string.Equals(record.DepotFile, AppState.ActiveFileRecord?.DepotFile, StringComparison.Ordinal)
            && record.IsDirectory == AppState.ActiveFileRecord?.IsDirectory;
    }

    private void ReconcileChangelistRecords(IReadOnlyList<ChangeRecord> changes)
    {
        Dictionary<string, ChangeRecord> existingByChange = _changelistRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.Change))
            .ToDictionary(record => record.Change, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingChanges = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < changes.Count; index++)
        {
            ChangeRecord incoming = changes[index];
            if (string.IsNullOrWhiteSpace(incoming.Change))
            {
                continue;
            }

            incomingChanges.Add(incoming.Change);
            if (existingByChange.TryGetValue(incoming.Change, out ChangeRecord? existing))
            {
                int currentIndex = _changelistRecords.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    _changelistRecords.Move(currentIndex, index);
                    existing = _changelistRecords[index];
                }

                _changelistRecords[index] = incoming;
            }
            else
            {
                _changelistRecords.Insert(index, incoming);
                existingByChange[incoming.Change] = incoming;
            }
        }

        for (int index = _changelistRecords.Count - 1; index >= 0; index--)
        {
            string changeId = _changelistRecords[index].Change;
            if (!string.IsNullOrWhiteSpace(changeId) && !incomingChanges.Contains(changeId))
            {
                _changelistRecords.RemoveAt(index);
            }
        }
    }

    private void ClearLoadedHistory()
    {
        AllHistoryItems.Clear();
        HistoryItems.Clear();
        AllFileHistoryItems.Clear();
        FileHistoryItems.Clear();
    }

    private void ReconcileHistoryItems(IReadOnlyList<ChangeRecord> records)
    {
        Dictionary<string, HistoryTreeRowViewModel> existingByChange = AllHistoryItems
            .Where(item => !string.IsNullOrWhiteSpace(item.Change))
            .ToDictionary(item => item.Change, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingChanges = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < records.Count; index++)
        {
            ChangeRecord incoming = records[index];
            if (string.IsNullOrWhiteSpace(incoming.Change))
            {
                continue;
            }

            incomingChanges.Add(incoming.Change);
            if (existingByChange.TryGetValue(incoming.Change, out HistoryTreeRowViewModel? existing))
            {
                existing.UpdateFrom(incoming);
                int currentIndex = AllHistoryItems.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    AllHistoryItems.Move(currentIndex, index);
                }
            }
            else
            {
                var row = new HistoryTreeRowViewModel(incoming);
                AllHistoryItems.Insert(index, row);
                existingByChange[incoming.Change] = row;
            }
        }

        for (int index = AllHistoryItems.Count - 1; index >= 0; index--)
        {
            if (!incomingChanges.Contains(AllHistoryItems[index].Change))
            {
                AllHistoryItems.RemoveAt(index);
            }
        }
    }

    private void ReconcileFileHistoryItems(FileLogRecord? fileLog)
    {
        List<(string Key, string DepotFile, long Revision, long Change, long Time, string User, string Action, string Description)> incomingRows = [];
        if (fileLog != null)
        {
            int count = Math.Min(
                fileLog.Revisions.Count,
                Math.Min(fileLog.Changes.Count,
                    Math.Min(fileLog.Times.Count,
                        Math.Min(fileLog.Users.Count,
                            Math.Min(fileLog.Actions.Count, fileLog.Descriptions.Count)))));

            for (int i = 0; i < count; i++)
            {
                string key = $"{fileLog.DepotFile}#{fileLog.Revisions[i]}";
                incomingRows.Add((
                    key,
                    fileLog.DepotFile,
                    fileLog.Revisions[i],
                    fileLog.Changes[i],
                    fileLog.Times[i],
                    fileLog.Users[i],
                    fileLog.Actions[i],
                    fileLog.Descriptions[i]));
            }
        }

        Dictionary<string, FileHistoryRowViewModel> existingByKey = AllFileHistoryItems
            .Where(item => !string.IsNullOrWhiteSpace(item.RevisionSpec))
            .ToDictionary(item => item.RevisionSpec, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingKeys = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < incomingRows.Count; index++)
        {
            var incoming = incomingRows[index];
            incomingKeys.Add(incoming.Key);
            if (existingByKey.TryGetValue(incoming.Key, out FileHistoryRowViewModel? existing))
            {
                existing.UpdateFrom(incoming.DepotFile, incoming.Revision, incoming.Change, incoming.Time, incoming.User, incoming.Action, incoming.Description);
                int currentIndex = AllFileHistoryItems.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    AllFileHistoryItems.Move(currentIndex, index);
                }
            }
            else
            {
                var row = new FileHistoryRowViewModel(incoming.DepotFile, incoming.Revision, incoming.Change, incoming.Time, incoming.User, incoming.Action, incoming.Description);
                AllFileHistoryItems.Insert(index, row);
                existingByKey[incoming.Key] = row;
            }
        }

        for (int index = AllFileHistoryItems.Count - 1; index >= 0; index--)
        {
            if (!incomingKeys.Contains(AllFileHistoryItems[index].RevisionSpec))
            {
                AllFileHistoryItems.RemoveAt(index);
            }
        }
    }

    private List<string> CaptureHistorySelectionKeys()
    {
        return HistorySource.RowSelection?.SelectedItems?
            .OfType<HistoryTreeRowViewModel>()
            .Where(item => !string.IsNullOrWhiteSpace(item.Change))
            .Select(item => item.Change)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];
    }

    private List<string> CaptureFileHistorySelectionKeys()
    {
        return FileHistorySource.RowSelection?.SelectedItems?
            .OfType<FileHistoryRowViewModel>()
            .Where(item => !string.IsNullOrWhiteSpace(item.RevisionSpec))
            .Select(item => item.RevisionSpec)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];
    }

    private void RestoreHistorySelection(IReadOnlyCollection<string> selectedKeys)
    {
        if (HistorySource.RowSelection == null)
        {
            return;
        }

        HistorySource.RowSelection.BeginBatchUpdate();
        try
        {
            HistorySource.RowSelection.Clear();
            foreach (string selectedKey in selectedKeys)
            {
                int index = -1;
                for (int i = 0; i < HistoryItems.Count; i++)
                {
                    if (string.Equals(HistoryItems[i].Change, selectedKey, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }

                if (index >= 0)
                {
                    HistorySource.RowSelection.Select(index);
                }
            }
        }
        finally
        {
            HistorySource.RowSelection.EndBatchUpdate();
        }
    }

    private void RestoreFileHistorySelection(IReadOnlyCollection<string> selectedKeys)
    {
        if (FileHistorySource.RowSelection == null)
        {
            return;
        }

        FileHistorySource.RowSelection.BeginBatchUpdate();
        try
        {
            FileHistorySource.RowSelection.Clear();
            foreach (string selectedKey in selectedKeys)
            {
                int index = -1;
                for (int i = 0; i < FileHistoryItems.Count; i++)
                {
                    if (string.Equals(FileHistoryItems[i].RevisionSpec, selectedKey, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }

                if (index >= 0)
                {
                    FileHistorySource.RowSelection.Select(index);
                }
            }
        }
        finally
        {
            FileHistorySource.RowSelection.EndBatchUpdate();
        }
    }
}
