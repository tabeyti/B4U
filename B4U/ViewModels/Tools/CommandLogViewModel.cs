using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Threading;
using B4U.Core.Extensions;
using B4U.Models;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Dockable tool that displays the in-app Perforce command log.
/// Phase 1 focuses on the envelope list UI and detail surface.
/// </summary>
public partial class CommandLogViewModel : ToolViewModelBase
{
    private const string DefaultDetailsText = "Select a command entry to view details.";

    private readonly ILogger _logger;
    private readonly ICommandLogService _commandLogService;
    private readonly IClipboardService _clipboardService;

    /// <summary>
    /// Complete set of command log entries currently tracked by this tool.
    /// </summary>
    public ObservableCollection<CommandLogEntry> AllEntries { get; } = [];

    /// <summary>
    /// Filtered set bound to the TreeDataGrid.
    /// </summary>
    public ObservableCollection<CommandLogEntry> VisibleEntries { get; } = [];

    /// <summary>
    /// Data source for grid rendering.
    /// </summary>
    public FlatTreeDataGridSource<CommandLogEntry> CommandSource { get; }

    [Reactive] private CommandLogEntry? _selectedEntry;
    [Reactive] private string _selectedDetailText = DefaultDetailsText;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private string _resultTotals = "0 / 0";
    [Reactive] private bool _isDetailsPanelExpanded = false;

    public CommandLogViewModel(ILogger logger, ICommandLogService commandLogService, IClipboardService clipboardService)
    {
        _logger = logger;
        _commandLogService = commandLogService;
        _clipboardService = clipboardService;
        IconKey = "mdi-console-line";
        Id = "CommandLog";
        Title = "Command Log";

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

        this.WhenAnyValue(vm => vm.TextFilter)
            .Subscribe(_ => ApplyFilter());

        this.WhenAnyValue(vm => vm.VisibleEntries.Count, vm => vm.AllEntries.Count,
                (visible, total) => $"{visible} / {total}")
            .BindTo(this, vm => vm.ResultTotals);

        foreach (CommandLogEntry entry in _commandLogService.GetEntriesSnapshot())
        {
            InsertEntryDescending(AllEntries, entry);
        }

        ApplyFilter();

        _commandLogService.EntryAdded += OnEntryAdded;
        _commandLogService.EntryUpdated += OnEntryUpdated;
        _commandLogService.Cleared += OnCleared;
    }

    [ReactiveCommand]
    private void ClearEntries()
    {
        _commandLogService.Clear();
        _logger.Debug("Cleared command log entries");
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
        await CopySelectedValuesAsync(x => x.CommandText, "command text");
    }

    [ReactiveCommand]
    private async Task CopySelectedConnection()
    {
        await CopySelectedValuesAsync(x => x.ConnectionKey, "connection");
    }

    [ReactiveCommand]
    private async Task CopySelectedDuration()
    {
        await CopySelectedValuesAsync(x => x.DurationMs.MillisToString(), "duration");
    }

    /// <summary>
    /// Toggles the details panel expanded state. Called on double-click.
    /// </summary>
    public void ToggleDetailsPanel()
    {
        IsDetailsPanelExpanded = !IsDetailsPanelExpanded;
    }

    private void OnEntryAdded(object? sender, CommandLogEntry entry)
    {
        Dispatcher.UIThread.Post(() =>
        {
            InsertEntryDescending(AllEntries, entry);
            ApplyFilter();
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

            ApplyFilter();
        });
    }

    private void OnCleared(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            AllEntries.Clear();
            VisibleEntries.Clear();
            SelectedEntry = null;
            SelectedDetailText = DefaultDetailsText;
        });
    }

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
    }

    private static bool PassesFilter(CommandLogEntry entry, string filter)
    {
        return entry.CommandText.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.Status.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || entry.ConnectionKey.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<CommandLogEntry> args)
    {
        SelectedEntry = CommandSource.RowSelection?.SelectedItem;
        SelectedDetailText = SelectedEntry?.DetailText ?? DefaultDetailsText;
    }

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

    private static void InsertEntryDescending(ObservableCollection<CommandLogEntry> entries, CommandLogEntry entry)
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
}
