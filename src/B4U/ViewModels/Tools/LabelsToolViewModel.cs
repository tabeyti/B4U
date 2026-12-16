using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using B4U.Common;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using DynamicData;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools;

public partial class LabelsToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly ILabelWorkflowService _labelWorkflowService;
    private readonly IClipboardService _clipboardService;
    private readonly ConnectionManager _connectionManager;
    private readonly Dictionary<string, LabelSpecRecord> _specCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<FilesFileRecord>> _filesCache = new(StringComparer.OrdinalIgnoreCase);
    private bool _hasLoaded;
    public LabelFilesGridViewModel LabelFilesGrid { get; }

    public ObservableCollection<LabelRecord> AllLabels { get; } = [];
    public ObservableCollection<LabelRecord> DisplayableLabels { get; } = [];
    public IReadOnlyList<LabelTypeFilter> TypeFilters { get; } =
        [LabelTypeFilter.All, LabelTypeFilter.Static, LabelTypeFilter.Automatic];
    public FlatTreeDataGridSource<LabelRecord> LabelsSource { get; }

    [Reactive] private LabelRecord? _selectedLabel;
    [Reactive] private LabelSpecRecord? _selectedLabelSpec;
    [Reactive] private IReadOnlyList<FilesFileRecord> _selectedLabelFiles = Array.Empty<FilesFileRecord>();
    [Reactive] private string _nameFilter = string.Empty;
    [Reactive] private string _ownerFilter = string.Empty;
    [Reactive] private string _pathFilter = string.Empty;
    [Reactive] private LabelTypeFilter _typeFilter = LabelTypeFilter.All;
    [Reactive] private int _selectedTabIndex;
    [Reactive] private string _statusText = "No labels loaded.";
    [Reactive] private FilesFileRecord? _selectedLabelFile;

    public LabelsToolViewModel(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        ILabelWorkflowService labelWorkflowService,
        IClipboardService clipboardService,
        ConnectionManager connectionManager,
        UserSettings userSettings)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _labelWorkflowService = labelWorkflowService;
        _clipboardService = clipboardService;
        _connectionManager = connectionManager;
        LabelFilesGrid = new LabelFilesGridViewModel(userSettings);

        IconKey = AppIconKeys.ToolLabels;
        Id = Title = "Labels";

        LabelsSource = new FlatTreeDataGridSource<LabelRecord>(DisplayableLabels)
        {
            Columns =
            {
                new TextColumn<LabelRecord, string>("Label", x => x.Label, width: new GridLength(220)),
                new TextColumn<LabelRecord, string>("Type", x => x.IsAutomatic ? "Automatic" : "Static", width: new GridLength(110)),
                new TextColumn<LabelRecord, string>("Owner", x => x.Owner, width: new GridLength(140)),
                new TextColumn<LabelRecord, DateTime>("Updated", x => DateTimeOffset.FromUnixTimeSeconds(x.Update).UtcDateTime, width: new GridLength(180)),
                new TextColumn<LabelRecord, DateTime>("Accessed", x => DateTimeOffset.FromUnixTimeSeconds(x.Access).UtcDateTime, width: new GridLength(180)),
                new TextColumn<LabelRecord, string>("Revision", x => x.Revision, width: new GridLength(140)),
                new TextColumn<LabelRecord, string>("Server", x => x.ServerId, width: new GridLength(120)),
                new TextColumn<LabelRecord, string>("Description", x => x.Description, width: new GridLength(2, GridUnitType.Star)),
            }
        };

        LabelsSource.RowSelection!.SingleSelect = true;
        LabelsSource.RowSelection.SelectionChanged += OnSelectionChanged;
        LabelFilesGrid.FilesSource.RowSelection!.SingleSelect = true;
        LabelFilesGrid.FilesSource.RowSelection.SelectionChanged += OnFilesSelectionChanged;

        this.WhenAnyValue(vm => vm.NameFilter, vm => vm.OwnerFilter, vm => vm.PathFilter, vm => vm.TypeFilter)
            .ThrottleOnScheduler(TimeSpan.FromMilliseconds(250), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_value =>
            {
                _ = Refresh();
            });

        this.WhenAnyValue(vm => vm.SelectedTabIndex)
            .Where(index => index == 1)
            .Subscribe(_value =>
            {
                _ = EnsureFilesLoadedAsync();
            });

        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (isActive, isSelected) => isActive || isSelected)
            .Where(isVisible => isVisible)
            .Subscribe(isVisible =>
            {
                if (_hasLoaded || _connectionManager.ActiveConnection is null)
                {
                    return;
                }

                _ = Refresh();
            });
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        if (_connectionManager.ActiveConnection is null)
        {
            ResetForConnectionChange();
            StatusText = "Connect to a Perforce server to load labels.";
            return;
        }

        try
        {
            IsLoading = true;
            var query = new LabelQuery
            {
                User = string.IsNullOrWhiteSpace(OwnerFilter) ? null : OwnerFilter.Trim(),
                FileSpec = string.IsNullOrWhiteSpace(PathFilter) ? null : PathFilter.Trim(),
                MaxResults = 500
            };

            IReadOnlyList<LabelRecord> labels = await _perforceService.LabelsAsync(query);
            IEnumerable<LabelRecord> filtered = labels;

            if (!string.IsNullOrWhiteSpace(NameFilter))
            {
                string term = NameFilter.Trim();
                filtered = filtered.Where(label =>
                    label.Label.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || label.Description.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            filtered = TypeFilter switch
            {
                LabelTypeFilter.Static => filtered.Where(label => !label.IsAutomatic),
                LabelTypeFilter.Automatic => filtered.Where(label => label.IsAutomatic),
                _ => filtered
            };

            AllLabels.Clear();
            AllLabels.AddRange(labels);

            ReplaceDisplayableLabels(filtered);

            if (DisplayableLabels.Count == 0)
            {
                SelectedLabel = null;
                SelectedLabelSpec = null;
                SelectedLabelFiles = Array.Empty<FilesFileRecord>();
                StatusText = "No labels matched the current filters.";
            }
            else
            {
                StatusText = $"Showing {DisplayableLabels.Count} of {AllLabels.Count} labels.";
            }

            _hasLoaded = true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load labels");
            await _notificationService.NotifyError(ex, "Failed to load labels");
            StatusText = "Failed to load labels.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<LabelRecord> args)
    {
        SelectedLabel = LabelsSource.RowSelection?.SelectedItem;
        await EnsureSpecLoadedAsync();

        if (SelectedTabIndex == 1)
        {
            await EnsureFilesLoadedAsync();
        }
    }

    private async Task EnsureSpecLoadedAsync()
    {
        if (SelectedLabel is null)
        {
            SelectedLabelSpec = null;
            return;
        }

        if (_specCache.TryGetValue(SelectedLabel.Label, out LabelSpecRecord? cached))
        {
            SelectedLabelSpec = cached;
            return;
        }

        try
        {
            LabelSpecRecord? spec = await _perforceService.GetLabelSpecAsync(SelectedLabel.Label);
            if (spec != null)
            {
                _specCache[SelectedLabel.Label] = spec;
                SelectedLabelSpec = spec;
            }
            else
            {
                SelectedLabelSpec = null;
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load label spec for {Label}", SelectedLabel.Label);
            await _notificationService.NotifyError(ex, "Failed to load label spec");
        }
    }

    private async Task EnsureFilesLoadedAsync()
    {
        if (SelectedLabel is null)
        {
            SelectedLabelFiles = Array.Empty<FilesFileRecord>();
            LabelFilesGrid.Clear();
            return;
        }

        if (_filesCache.TryGetValue(SelectedLabel.Label, out IReadOnlyList<FilesFileRecord>? files))
        {
            SelectedLabelFiles = files;
            LabelFilesGrid.SetFiles(files);
            return;
        }

        try
        {
            IReadOnlyList<FilesFileRecord> loadedFiles = await _perforceService.LabelFilesAsync(SelectedLabel.Label, maxFiles: 1000);
            _filesCache[SelectedLabel.Label] = loadedFiles;
            SelectedLabelFiles = loadedFiles;
            LabelFilesGrid.SetFiles(loadedFiles);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load label files for {Label}", SelectedLabel.Label);
            await _notificationService.NotifyError(ex, "Failed to load label files");
        }
    }

    private void OnFilesSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<FilesFileRecord> args)
    {
        SelectedLabelFile = LabelFilesGrid.FilesSource.RowSelection?.SelectedItem;
    }

    public async Task OnConnectionChangedAsync(bool reloadIfVisible = true)
    {
        ResetForConnectionChange();
        if (reloadIfVisible && (IsActive || IsSelected))
        {
            await Refresh();
        }
    }

    /// <summary>
    /// Loads and selects a label by exact name.
    /// </summary>
    public async Task ShowLabelAsync(string labelName)
    {
        if (string.IsNullOrWhiteSpace(labelName))
        {
            return;
        }

        NameFilter = labelName.Trim();
        OwnerFilter = string.Empty;
        PathFilter = string.Empty;
        TypeFilter = LabelTypeFilter.All;
        await Refresh();
        await RefreshAndReselectAsync(labelName.Trim());

        if (SelectedLabel is null)
        {
            await _notificationService.NotifyWarning($"Label '{labelName}' was not found.", "Go To Spec");
        }
    }

    public void ResetForConnectionChange()
    {
        _hasLoaded = false;
        _specCache.Clear();
        _filesCache.Clear();
        AllLabels.Clear();
        ReplaceDisplayableLabels([]);
        SelectedLabel = null;
        SelectedLabelSpec = null;
        SelectedLabelFiles = Array.Empty<FilesFileRecord>();
        SelectedLabelFile = null;
        LabelFilesGrid.Clear();
        StatusText = "No labels loaded.";
    }

    [ReactiveCommand]
    private async Task NewLabel()
    {
        bool changed = await _labelWorkflowService.CreateLabelAsync();
        if (changed)
        {
            await Refresh();
        }
    }

    [ReactiveCommand]
    private async Task EditSelectedLabel()
    {
        if (SelectedLabel is null)
        {
            return;
        }

        string labelName = SelectedLabel.Label;
        bool changed = await _labelWorkflowService.EditLabelAsync(labelName);
        if (changed)
        {
            await RefreshAndReselectAsync(labelName);
        }
    }

    [ReactiveCommand]
    private async Task CloneSelectedLabel()
    {
        if (SelectedLabel is null)
        {
            return;
        }

        bool changed = await _labelWorkflowService.CloneLabelAsync(SelectedLabel.Label);
        if (changed)
        {
            await Refresh();
        }
    }

    [ReactiveCommand]
    private async Task DeleteSelectedLabel()
    {
        if (SelectedLabel is null)
        {
            return;
        }

        bool changed = await _labelWorkflowService.DeleteLabelAsync(SelectedLabel);
        if (changed)
        {
            await Refresh();
        }
    }

    [ReactiveCommand]
    private async Task SyncSelectedLabel()
    {
        if (SelectedLabel is null)
        {
            return;
        }

        List<string> selectedPaths = [];
        if (SelectedLabelFile is { DepotFile.Length: > 0 })
        {
            selectedPaths.Add(SelectedLabelFile.DepotFile);
        }

        await _labelWorkflowService.SyncToLabelAsync(SelectedLabel.Label, selectedPaths);
    }

    [ReactiveCommand]
    private async Task ShowSelectedFileInNavigator()
    {
        if (SelectedLabelFile is null)
        {
            return;
        }

        await _labelWorkflowService.ShowLabelFileInNavigatorAsync(SelectedLabelFile);
    }

    [ReactiveCommand]
    private async Task ShowSelectedFileInHistory()
    {
        if (SelectedLabelFile is null)
        {
            return;
        }

        await _labelWorkflowService.ShowLabelFileInHistoryAsync(SelectedLabelFile);
    }

    [ReactiveCommand]
    private async Task DiffSelectedFileAgainstWorkspace()
    {
        if (SelectedLabelFile is null)
        {
            return;
        }

        await _labelWorkflowService.DiffLabelFileAgainstWorkspaceAsync(SelectedLabelFile);
    }

    [ReactiveCommand]
    private async Task CopySelectedFileDepotPath()
    {
        if (SelectedLabelFile is null || string.IsNullOrWhiteSpace(SelectedLabelFile.DepotFile))
        {
            return;
        }

        await _clipboardService.SetTextAsync(SelectedLabelFile.DepotFile);
        await _notificationService.NotifyInfo("Copied depot path.", "Labels");
    }

    [ReactiveCommand]
    private async Task CopySelectedFileRevisionSpec()
    {
        if (SelectedLabelFile is null || string.IsNullOrWhiteSpace(SelectedLabelFile.DepotFile) || string.IsNullOrWhiteSpace(SelectedLabelFile.Rev))
        {
            return;
        }

        await _clipboardService.SetTextAsync($"{SelectedLabelFile.DepotFile}#{SelectedLabelFile.Rev}");
        await _notificationService.NotifyInfo("Copied revision spec.", "Labels");
    }

    private async Task RefreshAndReselectAsync(string labelName)
    {
        await Refresh();
        int index = DisplayableLabels
            .Select((label, i) => new { label, i })
            .FirstOrDefault(x => string.Equals(x.label.Label, labelName, StringComparison.OrdinalIgnoreCase))
            ?.i ?? -1;
        if (index >= 0)
        {
            LabelsSource.RowSelection?.Select(index);
        }
    }

    private void ReplaceDisplayableLabels(IEnumerable<LabelRecord> labels)
    {
        LabelsSource.RowSelection?.Clear();
        SelectedLabel = null;
        SelectedLabelSpec = null;
        SelectedLabelFiles = Array.Empty<FilesFileRecord>();
        SelectedLabelFile = null;

        DisplayableLabels.Clear();
        DisplayableLabels.AddRange(labels);
    }
}

public enum LabelTypeFilter
{
    All,
    Static,
    Automatic
}
