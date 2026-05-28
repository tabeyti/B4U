using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Threading;
using B4U.Common;
using B4U.Core.Extensions;
using B4U.Models;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Which log source is currently displayed.
/// </summary>
public enum CommandLogMode
{
    Perforce,
    Swarm
}

/// <summary>
/// Dockable tool that displays the in-app Perforce and Swarm command logs.
/// A segmented toggle at the top switches between the two sources.
/// </summary>
public partial class CommandLogViewModel : ToolViewModelBase
{
    private const string DefaultDetailsText = "Select a command entry to view details.";

    private readonly ILogger _logger;
    private readonly ICommandLogService _commandLogService;
    private readonly ISwarmCommandLogService _swarmCommandLogService;
    private readonly IClipboardService _clipboardService;
    private readonly Subject<Unit> _filterRequested = new();
    private readonly Subject<Unit> _swarmFilterRequested = new();
    private readonly IDisposable _filterSubscription;
    private readonly IDisposable _swarmFilterSubscription;
    private readonly IDisposable _runningCommandsTimer;

    /// <summary>
    /// Available modes for the segmented toggle.
    /// </summary>
    public IReadOnlyList<CommandLogMode> Modes { get; } = [CommandLogMode.Perforce, CommandLogMode.Swarm];

    /// <summary>
    /// Reusable SelectionList options for command log mode selection.
    /// </summary>
    public IReadOnlyList<SelectionListOption> ModeOptions { get; } =
    [
        new SelectionListOption("Perforce", CommandLogMode.Perforce, AppIconKeys.EntityServer),
        new SelectionListOption("Swarm", CommandLogMode.Swarm, AppIconKeys.EntityWeb)
    ];

    // ── Perforce ──

    /// <summary>
    /// Complete set of Perforce command log entries.
    /// </summary>
    public ObservableCollection<CommandLogEntry> AllEntries { get; } = [];

    /// <summary>
    /// Filtered Perforce entries bound to the TreeDataGrid.
    /// </summary>
    public ObservableCollection<CommandLogEntry> VisibleEntries { get; } = [];

    /// <summary>
    /// Data source for Perforce grid rendering.
    /// </summary>
    public FlatTreeDataGridSource<CommandLogEntry> CommandSource { get; }

    // ── Swarm ──

    /// <summary>
    /// Complete set of Swarm HTTP API log entries.
    /// </summary>
    public ObservableCollection<SwarmCommandLogEntry> AllSwarmEntries { get; } = [];

    /// <summary>
    /// Filtered Swarm entries bound to the TreeDataGrid.
    /// </summary>
    public ObservableCollection<SwarmCommandLogEntry> VisibleSwarmEntries { get; } = [];

    /// <summary>
    /// Data source for Swarm grid rendering.
    /// </summary>
    public FlatTreeDataGridSource<SwarmCommandLogEntry> SwarmSource { get; }

    // ── Shared state ──

    [Reactive] private CommandLogMode _selectedMode = CommandLogMode.Perforce;
    [Reactive] private SelectionListOption? _selectedModeOption;
    [Reactive] private CommandLogEntry? _selectedEntry;
    [Reactive] private SwarmCommandLogEntry? _selectedSwarmEntry;
    [Reactive] private string _selectedDetailText = DefaultDetailsText;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private string _resultTotals = "0 / 0";
    [Reactive] private bool _isDetailsPanelExpanded = false;
    [Reactive] private bool _isPerforceMode = true;
    [Reactive] private bool _isSwarmMode = false;
    [Reactive] private long _durationRefreshTick;

    public CommandLogViewModel(
        ILogger logger,
        ICommandLogService commandLogService,
        ISwarmCommandLogService swarmCommandLogService,
        IClipboardService clipboardService)
    {
        _logger = logger;
        _commandLogService = commandLogService;
        _swarmCommandLogService = swarmCommandLogService;
        _clipboardService = clipboardService;
        IconKey = AppIconKeys.ToolCommandLog;
        Id = "CommandLog";
        Title = "Command Log";

        // ── Perforce grid ──
        CommandSource = new FlatTreeDataGridSource<CommandLogEntry>(VisibleEntries)
        {
            Columns =
            {
                new TextColumn<CommandLogEntry, string>(
                    "Time",
                    x => x.StartedAtUtc.ToLocalTime().ToString("HH:mm:ss.fff"),
                    width: new GridLength(140),
                    options: new TextColumnOptions<CommandLogEntry>
                    {
                        CompareAscending = (x, y) => (x?.StartedAtUtc ?? DateTime.MinValue).CompareTo(y?.StartedAtUtc ?? DateTime.MinValue),
                        CompareDescending = (x, y) => (y?.StartedAtUtc ?? DateTime.MinValue).CompareTo(x?.StartedAtUtc ?? DateTime.MinValue)
                    }),
                new TemplateColumn<CommandLogEntry>(
                    "Status",
                    "StatusCell",
                    width: new GridLength(140),
                    options: new TemplateColumnOptions<CommandLogEntry>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Status, y?.Status),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Status, x?.Status)
                    }),
                new TemplateColumn<CommandLogEntry>(
                    "Duration",
                    "DurationCell",
                    width: new GridLength(110),
                    options: new TemplateColumnOptions<CommandLogEntry>
                    {
                        CompareAscending = (x, y) => (x?.DurationMs ?? 0).CompareTo(y?.DurationMs ?? 0),
                        CompareDescending = (x, y) => (y?.DurationMs ?? 0).CompareTo(x?.DurationMs ?? 0)
                    }),
                new TextColumn<CommandLogEntry, string>(
                    "Connection",
                    x => x.ConnectionKey,
                    width: new GridLength(1.6, GridUnitType.Star)),
                new TextColumn<CommandLogEntry, string>(
                    "Command",
                    x => x.CommandText,
                    width: new GridLength(3.5, GridUnitType.Star))
            }
        };

        CommandSource.RowSelection!.SingleSelect = false;
        CommandSource.RowSelection.SelectionChanged += OnSelectionChanged;

        // ── Swarm grid ──
        SwarmSource = new FlatTreeDataGridSource<SwarmCommandLogEntry>(VisibleSwarmEntries)
        {
            Columns =
            {
                new TextColumn<SwarmCommandLogEntry, string>(
                    "Time",
                    x => x.StartedAtUtc.ToLocalTime().ToString("HH:mm:ss.fff"),
                    width: new GridLength(140),
                    options: new TextColumnOptions<SwarmCommandLogEntry>
                    {
                        CompareAscending = (x, y) => (x?.StartedAtUtc ?? DateTime.MinValue).CompareTo(y?.StartedAtUtc ?? DateTime.MinValue),
                        CompareDescending = (x, y) => (y?.StartedAtUtc ?? DateTime.MinValue).CompareTo(x?.StartedAtUtc ?? DateTime.MinValue)
                    }),
                new TemplateColumn<SwarmCommandLogEntry>(
                    "Status",
                    "SwarmStatusCell",
                    width: new GridLength(140),
                    options: new TemplateColumnOptions<SwarmCommandLogEntry>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Status, y?.Status),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Status, x?.Status)
                    }),
                new TemplateColumn<SwarmCommandLogEntry>(
                    "Duration",
                    "SwarmDurationCell",
                    width: new GridLength(110),
                    options: new TemplateColumnOptions<SwarmCommandLogEntry>
                    {
                        CompareAscending = (x, y) => (x?.DurationMs ?? 0).CompareTo(y?.DurationMs ?? 0),
                        CompareDescending = (x, y) => (y?.DurationMs ?? 0).CompareTo(x?.DurationMs ?? 0)
                    }),
                new TextColumn<SwarmCommandLogEntry, string>(
                    "Method",
                    x => x.HttpMethod,
                    width: new GridLength(80)),
                new TextColumn<SwarmCommandLogEntry, string>(
                    "API",
                    x => x.ApiVersion,
                    width: new GridLength(70)),
                new TextColumn<SwarmCommandLogEntry, string>(
                    "Server",
                    x => x.ServerUrl,
                    width: new GridLength(1.4, GridUnitType.Star)),
                new TextColumn<SwarmCommandLogEntry, string>(
                    "Request",
                    x => x.RequestPath,
                    width: new GridLength(3.5, GridUnitType.Star))
            }
        };

        SwarmSource.RowSelection!.SingleSelect = false;
        SwarmSource.RowSelection.SelectionChanged += OnSwarmSelectionChanged;

        // ── Mode switch ──
        this.WhenAnyValue(vm => vm.SelectedMode)
            .Subscribe(mode =>
            {
                IsPerforceMode = mode == CommandLogMode.Perforce;
                IsSwarmMode = mode == CommandLogMode.Swarm;
                SelectedDetailText = DefaultDetailsText;
                SelectedModeOption = ResolveModeOption(mode);
                if (IsPerforceMode) ApplyFilter();
                else ApplySwarmFilter();
            });

        this.WhenAnyValue(vm => vm.SelectedModeOption)
            .Where(option => option?.Value is CommandLogMode)
            .Subscribe(option =>
            {
                if (option?.Value is CommandLogMode mode && mode != SelectedMode)
                {
                    SelectedMode = mode;
                }
            });

        // ── Filtering ──
        this.WhenAnyValue(vm => vm.TextFilter)
            .Skip(1)
            .Throttle(TimeSpan.FromMilliseconds(150))
            .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ =>
            {
                if (IsPerforceMode) ApplyFilter();
                else ApplySwarmFilter();
            });

        _filterSubscription = _filterRequested
            .Throttle(TimeSpan.FromMilliseconds(100))
            .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => { if (IsPerforceMode) ApplyFilter(); else UpdateResultTotals(); });

        _swarmFilterSubscription = _swarmFilterRequested
            .Throttle(TimeSpan.FromMilliseconds(100))
            .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => { if (IsSwarmMode) ApplySwarmFilter(); else UpdateResultTotals(); });

        // ── Load P4 snapshot ──
        foreach (CommandLogEntry entry in _commandLogService.GetEntriesSnapshot())
        {
            InsertEntryDescending(AllEntries, entry);
        }

        ApplyFilter();

        // ── Load Swarm snapshot ──
        foreach (SwarmCommandLogEntry entry in _swarmCommandLogService.GetEntriesSnapshot())
        {
            InsertSwarmEntryDescending(AllSwarmEntries, entry);
        }

        ApplySwarmFilter();

        // ── P4 events ──
        _commandLogService.EntryAdded += OnEntryAdded;
        _commandLogService.EntryUpdated += OnEntryUpdated;
        _commandLogService.Cleared += OnCleared;

        // ── Swarm events ──
        _swarmCommandLogService.EntryAdded += OnSwarmEntryAdded;
        _swarmCommandLogService.EntryUpdated += OnSwarmEntryUpdated;
        _swarmCommandLogService.Cleared += OnSwarmCleared;

        SelectedModeOption = ResolveModeOption(SelectedMode);

        // Timer to refresh running commands every 500ms for real-time duration display
        _runningCommandsTimer = Observable
            .Interval(TimeSpan.FromMilliseconds(500))
            .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => RefreshRunningCommandDurations());
    }

    private void RefreshRunningCommandDurations()
    {
        bool hasRunningEntries = false;

        if (IsPerforceMode)
        {
            for (int i = 0; i < VisibleEntries.Count; i++)
            {
                if (VisibleEntries[i].IsRunning)
                {
                    hasRunningEntries = true;
                    break;
                }
            }
        }
        else
        {
            for (int i = 0; i < VisibleSwarmEntries.Count; i++)
            {
                if (VisibleSwarmEntries[i].IsRunning)
                {
                    hasRunningEntries = true;
                    break;
                }
            }
        }

        if (hasRunningEntries)
        {
            DurationRefreshTick++;
        }
    }

    private void UpdateResultTotals()
    {
        if (IsPerforceMode)
        {
            ResultTotals = $"{VisibleEntries.Count} / {AllEntries.Count}";
        }
        else
        {
            ResultTotals = $"{VisibleSwarmEntries.Count} / {AllSwarmEntries.Count}";
        }
    }

    [ReactiveCommand]
    private void ClearEntries()
    {
        if (IsPerforceMode)
        {
            _commandLogService.Clear();
            _logger.Debug("Cleared Perforce command log entries");
        }
        else
        {
            _swarmCommandLogService.Clear();
            _logger.Debug("Cleared Swarm command log entries");
        }
    }

    [ReactiveCommand]
    private void CancelCommand(CommandLogEntry commandEntry)
    {
        if (commandEntry is not { Status: "Running", IsCancellable: true } entry)
        {
            _logger.Debug("Cancel requested but no cancellable running command is selected");
            return;
        }

        bool cancelled = _commandLogService.RequestCancellation(entry.Id);
        _logger.Debug("Cancel request for command {CommandId}: {Result}", entry.Id, cancelled ? "accepted" : "rejected");
    }

    [ReactiveCommand]
    private void CancelSelectedCommand()
    {
        if (SelectedEntry is not { Status: "Running", IsCancellable: true } entry)
        {
            _logger.Debug("Cancel requested but no cancellable running command is selected");
            return;
        }

        bool cancelled = _commandLogService.RequestCancellation(entry.Id);
        _logger.Debug("Cancel request for command {CommandId}: {Result}", entry.Id, cancelled ? "accepted" : "rejected");
    }

    [ReactiveCommand]
    private async Task CopySelectedCommandText()
    {
        if (IsPerforceMode)
            await CopySelectedValuesAsync(x => x.CommandText, "command text");
        else
            await CopySelectedSwarmValuesAsync(x => x.RequestUrl, "request URL");
    }

    [ReactiveCommand]
    private async Task CopySelectedConnection()
    {
        if (IsPerforceMode)
            await CopySelectedValuesAsync(x => x.ConnectionKey, "connection");
        else
            await CopySelectedSwarmValuesAsync(x => x.ServerUrl, "server");
    }

    [ReactiveCommand]
    private async Task CopySelectedDuration()
    {
        if (IsPerforceMode)
            await CopySelectedValuesAsync(x => x.DurationMs.MillisToString(), "duration");
        else
            await CopySelectedSwarmValuesAsync(x => x.DurationMs.MillisToString(), "duration");
    }

    /// <summary>
    /// Toggles the details panel expanded state. Called on double-click.
    /// </summary>
    public void ToggleDetailsPanel()
    {
        IsDetailsPanelExpanded = !IsDetailsPanelExpanded;
    }

    // ── Perforce events ──

    private void OnEntryAdded(object? sender, CommandLogEntry entry)
    {
        Dispatcher.UIThread.Post(() =>
        {
            InsertEntryDescending(AllEntries, entry);
            _filterRequested.OnNext(Unit.Default);
        });
    }

    private void OnEntryUpdated(object? sender, CommandLogEntry entry)
    {
        Dispatcher.UIThread.Post(() =>
        {
            int index = FindEntryIndex(AllEntries, entry.Id);
            if (index >= 0)
            {
                AllEntries.RemoveAt(index);
            }

            InsertEntryDescending(AllEntries, entry);

            if (SelectedEntry?.Id == entry.Id)
            {
                SelectedEntry = entry;
                SelectedDetailText = entry.DetailText;
            }

            _filterRequested.OnNext(Unit.Default);
        });
    }

    private void OnCleared(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            AllEntries.Clear();
            VisibleEntries.Clear();
            SelectedEntry = null;
            if (IsPerforceMode) SelectedDetailText = DefaultDetailsText;
            UpdateResultTotals();
        });
    }

    // ── Swarm events ──

    private void OnSwarmEntryAdded(object? sender, SwarmCommandLogEntry entry)
    {
        Dispatcher.UIThread.Post(() =>
        {
            InsertSwarmEntryDescending(AllSwarmEntries, entry);
            _swarmFilterRequested.OnNext(Unit.Default);
        });
    }

    private void OnSwarmEntryUpdated(object? sender, SwarmCommandLogEntry entry)
    {
        Dispatcher.UIThread.Post(() =>
        {
            int index = FindSwarmEntryIndex(AllSwarmEntries, entry.Id);
            if (index >= 0)
            {
                AllSwarmEntries.RemoveAt(index);
            }

            InsertSwarmEntryDescending(AllSwarmEntries, entry);

            if (SelectedSwarmEntry?.Id == entry.Id)
            {
                SelectedSwarmEntry = entry;
                SelectedDetailText = entry.DetailText;
            }

            _swarmFilterRequested.OnNext(Unit.Default);
        });
    }

    private void OnSwarmCleared(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            AllSwarmEntries.Clear();
            VisibleSwarmEntries.Clear();
            SelectedSwarmEntry = null;
            if (IsSwarmMode) SelectedDetailText = DefaultDetailsText;
            UpdateResultTotals();
        });
    }

    // ── Filtering ──

    private void ApplyFilter()
    {
        string filter = TextFilter?.Trim() ?? string.Empty;
        bool hasFilter = !string.IsNullOrWhiteSpace(filter);

        VisibleEntries.Clear();
        foreach (CommandLogEntry entry in AllEntries)
        {
            if (hasFilter && !PassesFilter(entry, filter))
            {
                continue;
            }

            VisibleEntries.Add(entry);
        }

        UpdateResultTotals();
    }

    private void ApplySwarmFilter()
    {
        string filter = TextFilter?.Trim() ?? string.Empty;
        bool hasFilter = !string.IsNullOrWhiteSpace(filter);

        VisibleSwarmEntries.Clear();
        foreach (SwarmCommandLogEntry entry in AllSwarmEntries)
        {
            if (hasFilter && !PassesSwarmFilter(entry, filter))
            {
                continue;
            }

            VisibleSwarmEntries.Add(entry);
        }

        UpdateResultTotals();
    }

    private static bool PassesFilter(CommandLogEntry entry, string filter)
    {
        return entry.CommandText.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.Status.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.ConnectionKey.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private static bool PassesSwarmFilter(SwarmCommandLogEntry entry, string filter)
    {
        return entry.CommandText.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.Status.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.ServerUrl.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.RequestPath.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    // ── Selection ──

    private void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<CommandLogEntry> args)
    {
        SelectedEntry = CommandSource.RowSelection?.SelectedItem;
        SelectedDetailText = SelectedEntry?.DetailText ?? DefaultDetailsText;
    }

    private void OnSwarmSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<SwarmCommandLogEntry> args)
    {
        SelectedSwarmEntry = SwarmSource.RowSelection?.SelectedItem;
        SelectedDetailText = SelectedSwarmEntry?.DetailText ?? DefaultDetailsText;
    }

    // ── Helpers ──

    private static int FindEntryIndex(ObservableCollection<CommandLogEntry> entries, Guid id)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindSwarmEntryIndex(ObservableCollection<SwarmCommandLogEntry> entries, Guid id)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private static void InsertEntryDescending(ObservableCollection<CommandLogEntry> entries, CommandLogEntry entry)
    {
        int index = 0;
        while (index < entries.Count && entries[index].StartedAtUtc > entry.StartedAtUtc)
        {
            index++;
        }

        entries.Insert(index, entry);
    }

    private static void InsertSwarmEntryDescending(ObservableCollection<SwarmCommandLogEntry> entries, SwarmCommandLogEntry entry)
    {
        int index = 0;
        while (index < entries.Count && entries[index].StartedAtUtc > entry.StartedAtUtc)
        {
            index++;
        }

        entries.Insert(index, entry);
    }

    private async Task CopySelectedValuesAsync(Func<CommandLogEntry, string> valueSelector, string valueName)
    {
        var selectedItems = CommandSource.RowSelection?.SelectedItems;
        if (selectedItems == null || selectedItems.Count == 0)
        {
            _logger.Debug("Copy {ValueName} requested but no command log rows are selected", valueName);
            return;
        }

        var values = new System.Text.StringBuilder();
        foreach (var entry in selectedItems)
        {
            if (entry == null) continue;
            string value = valueSelector(entry);
            if (!string.IsNullOrWhiteSpace(value))
            {
                if (values.Length > 0)
                {
                    values.AppendLine();
                }
                values.Append(value);
            }
        }

        if (values.Length == 0)
        {
            _logger.Debug("Copy {ValueName} requested but selected values are empty", valueName);
            return;
        }

        bool copied = await _clipboardService.SetTextAsync(values.ToString());
        if (!copied)
        {
            _logger.Warning("Copy {ValueName} requested but clipboard write failed", valueName);
        }
    }

    private async Task CopySelectedSwarmValuesAsync(Func<SwarmCommandLogEntry, string> valueSelector, string valueName)
    {
        var selectedItems = SwarmSource.RowSelection?.SelectedItems;
        if (selectedItems == null || selectedItems.Count == 0)
        {
            _logger.Debug("Copy {ValueName} requested but no Swarm log rows are selected", valueName);
            return;
        }

        var values = new System.Text.StringBuilder();
        foreach (var entry in selectedItems)
        {
            if (entry == null) continue;
            string value = valueSelector(entry);
            if (!string.IsNullOrWhiteSpace(value))
            {
                if (values.Length > 0)
                {
                    values.AppendLine();
                }
                values.Append(value);
            }
        }

        if (values.Length == 0)
        {
            _logger.Debug("Copy {ValueName} requested but selected Swarm values are empty", valueName);
            return;
        }

        bool copied = await _clipboardService.SetTextAsync(values.ToString());
        if (!copied)
        {
            _logger.Warning("Copy {ValueName} requested but clipboard write failed", valueName);
        }
    }

    private SelectionListOption ResolveModeOption(CommandLogMode mode)
    {
        return ModeOptions[mode == CommandLogMode.Perforce ? 0 : 1];
    }
}
