using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using B4U.Common;
using B4U.Models.TimeLapse;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Tools;

public partial class TimeLapseToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly ITimeLapseService _timeLapseService;
    private readonly AppState _appState;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;
    private FStatRecord? _pendingFileRecord;
    private bool _isApplyingIndex;
    private int _indexLoadVersion;

    [Reactive] private string _currentPath = string.Empty;
    [Reactive] private string _statusText = "Select a file and open Time-lapse.";
    [Reactive] private int _maxRevisions = 200;
    [Reactive] private int _contentRangeStart;
    [Reactive] private int _contentRangeEnd;
    [Reactive] private int _selectedRevisionIndex = -1;
    [Reactive] private TimeLapseMode _mode = TimeLapseMode.SingleRevision;
    [Reactive] private TimeLapseScale _scale = TimeLapseScale.Revisions;
    [Reactive] private bool _showUserInformation = true;
    [Reactive] private bool _showAging = true;
    [Reactive] private TimeLapseRevision? _selectedRevision;
    [Reactive] private TimeLapseLine? _selectedLine;
    [Reactive] private string _selectedChange = string.Empty;
    [Reactive] private IReadOnlyList<TimeLapseRevision> _revisions = [];
    [Reactive] private IReadOnlyList<TimeLapseRevision> _visibleRevisions = [];
    [Reactive] private IReadOnlyList<TimeLapseLine> _lines = [];
    private IReadOnlyList<TimeLapseLine> AllLines { get; set; } = [];
    [Reactive] private bool _wordWrapEnabled;
    [Reactive] private int _fontSize = 12;
    [Reactive] private HsvColor _agingStartColor = Color.Parse("#2D8C78").ToHsv();
    [Reactive] private HsvColor _agingEndColor = Color.Parse("#4DBA63").ToHsv();

    public IReadOnlyList<TimeLapseMode> ModeOptions { get; } = [TimeLapseMode.SingleRevision];
    public IReadOnlyList<TimeLapseScale> ScaleOptions { get; } = [TimeLapseScale.Revisions, TimeLapseScale.Changelists];

    public string EditorText => string.Join(Environment.NewLine, Lines.Select(line => line.Text));
    public string LanguageExtension => Path.GetExtension(CurrentPath);
    public string RevisionText => SelectedRevision?.RevisionSpec ?? string.Empty;
    public string SubmittedText => SelectedRevision?.SubmittedAt?.ToString("g", CultureInfo.CurrentCulture) ?? string.Empty;
    public string ChangelistText => SelectedRevision?.Change > 0 ? SelectedRevision.Change.ToString(CultureInfo.InvariantCulture) : string.Empty;
    public string FileSizeText => FormatFileSize(SelectedRevision?.FileSize ?? 0);
    public string DescriptionText => SelectedRevision?.Description ?? string.Empty;
    public string SelectedUser => SelectedRevision?.User ?? string.Empty;
    public string SelectedClient => SelectedRevision?.Client ?? string.Empty;
    public string SelectedAction => SelectedRevision?.Action ?? string.Empty;
    public string SelectedFileType => SelectedRevision?.FileType ?? string.Empty;
    public Color AgingStartRgbColor => AgingStartColor.ToRgb();
    public Color AgingEndRgbColor => AgingEndColor.ToRgb();
    public bool HasRevision => !string.IsNullOrWhiteSpace(RevisionText);
    public bool HasSelectedUser => !string.IsNullOrWhiteSpace(SelectedUser);
    public bool HasSubmitted => !string.IsNullOrWhiteSpace(SubmittedText);
    public bool HasChangelist => !string.IsNullOrWhiteSpace(ChangelistText);
    public bool HasClient => !string.IsNullOrWhiteSpace(SelectedClient);
    public bool HasAction => !string.IsNullOrWhiteSpace(SelectedAction);
    public bool HasFileType => !string.IsNullOrWhiteSpace(SelectedFileType);
    public bool HasFileSize => !string.IsNullOrWhiteSpace(FileSizeText);
    public bool HasDescription => !string.IsNullOrWhiteSpace(DescriptionText);

    public TimeLapseToolViewModel(
        ILogger logger,
        ITimeLapseService timeLapseService,
        AppState appState,
        IToolNavigationService toolNavigationService,
        IDiffCoordinatorService diffCoordinatorService,
        IClipboardService clipboardService,
        INotificationService notificationService,
        IToolPreferenceService? toolPreferenceService = null)
    {
        _logger = logger;
        _timeLapseService = timeLapseService;
        _appState = appState;
        _toolNavigationService = toolNavigationService;
        _diffCoordinatorService = diffCoordinatorService;
        _clipboardService = clipboardService;
        _notificationService = notificationService;

        Id = "TimeLapse";
        Title = "Time-lapse";
        IconKey = AppIconKeys.ToolTimeLapse;

        this.WhenAnyValue(vm => vm.MaxRevisions)
            .Subscribe(value =>
            {
                int clamped = Math.Clamp(value, 1, 5000);
                if (clamped != value)
                {
                    MaxRevisions = clamped;
                }
            });

        this.WhenAnyValue(vm => vm.ContentRangeStart, vm => vm.ContentRangeEnd)
            .Subscribe(_ =>
            {
                if (!_isApplyingIndex)
                {
                    RebuildVisibleRevisions(selectLatest: false);
                }
            });

        this.WhenAnyValue(vm => vm.SelectedRevisionIndex)
            .Subscribe(index =>
            {
                if (_isApplyingIndex || index < 0 || index >= VisibleRevisions.Count)
                {
                    return;
                }

                SelectRevision(VisibleRevisions[index]);
            });

        this.WhenAnyValue(vm => vm.SelectedLine)
            .Subscribe(line =>
            {
                if (line != null)
                {
                    SelectedChange = line.Change;
                }
            });

        this.WhenAnyValue(vm => vm.SelectedRevision)
            .Subscribe(_ => RaiseSelectedRevisionPropertiesChanged());

        this.WhenAnyValue(vm => vm.Lines)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(EditorText)));

        this.WhenAnyValue(vm => vm.CurrentPath)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(LanguageExtension)));

        this.WhenAnyValue(vm => vm.AgingStartColor)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(AgingStartRgbColor)));

        this.WhenAnyValue(vm => vm.AgingEndColor)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(AgingEndRgbColor)));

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

        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (active, selected) => active || selected)
            .DistinctUntilChanged()
            .Where(isVisible => isVisible)
            .Subscribe(_ =>
            {
                Dispatcher.UIThread.Post(async () => await RefreshCurrentContextAsync(), DeferredDispatchPriority);
            });

        InitializeToolPreferences(toolPreferenceService);
        RegisterToolPreference(nameof(MaxRevisions), nameof(MaxRevisions), () => MaxRevisions, value => MaxRevisions = Math.Clamp(value, 1, 5000));
        RegisterToolPreference(nameof(Mode), nameof(Mode), () => Mode, value => Mode = value);
        RegisterToolPreference(nameof(Scale), nameof(Scale), () => Scale, value => Scale = value);
        RegisterToolPreference(nameof(ShowUserInformation), nameof(ShowUserInformation), () => ShowUserInformation, value => ShowUserInformation = value);
        RegisterToolPreference(nameof(ShowAging), nameof(ShowAging), () => ShowAging, value => ShowAging = value);
        RegisterToolPreference(nameof(WordWrapEnabled), nameof(WordWrapEnabled), () => WordWrapEnabled, value => WordWrapEnabled = value);
        RegisterToolPreference(nameof(FontSize), nameof(FontSize), () => FontSize, value => FontSize = Math.Clamp(value, 8, 48));
    }

    [ReactiveCommand]
    private Task Refresh()
    {
        return RefreshCurrentContextAsync();
    }

    [ReactiveCommand]
    private async Task OpenChangelist()
    {
        if (SelectedRevision?.Change > 0)
        {
            await _toolNavigationService.OpenSubmittedChangeByIdAsync(SelectedRevision.Change);
        }
    }

    [ReactiveCommand]
    private async Task DiffPrevious()
    {
        if (SelectedRevision == null || SelectedRevision.Revision <= 1)
        {
            return;
        }

        string leftSpec = $"{SelectedRevision.DepotFile}#{SelectedRevision.Revision - 1}";
        await _diffCoordinatorService.ShowExplicitDiffAsync(leftSpec, SelectedRevision.RevisionSpec);
    }

    [ReactiveCommand]
    private async Task BlameRevision()
    {
        if (SelectedRevision == null)
        {
            return;
        }

        await _toolNavigationService.ShowBlameAsync(BlameRequest.ForFileSpec(SelectedRevision.RevisionSpec));
    }

    [ReactiveCommand]
    private async Task CopyRevisionSpec()
    {
        if (SelectedRevision == null)
        {
            return;
        }

        bool copied = await _clipboardService.SetTextAsync(SelectedRevision.RevisionSpec);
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
        int loadVersion = Interlocked.Increment(ref _indexLoadVersion);
        try
        {
            IsLoading = true;
            CurrentPath = fileRecord.DepotFile;
            StatusText = "Loading time-lapse history...";
            TimeLapseIndex index = await _timeLapseService.LoadIndexAsync(fileRecord.DepotFile, MaxRevisions);
            if (loadVersion != Volatile.Read(ref _indexLoadVersion))
            {
                return;
            }

            ApplyIndex(index);
            StatusText = index.Revisions.Count == 0
                ? "No revisions returned for this file."
                : $"Loaded {index.Revisions.Count} revisions and {index.Lines.Count} annotated lines.";
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load time-lapse history for {DepotFile}", fileRecord.DepotFile);
            StatusText = "Failed to load time-lapse history.";
            await _notificationService.NotifyError(ex, "Time-lapse");
        }
        finally
        {
            if (loadVersion == Volatile.Read(ref _indexLoadVersion))
            {
                IsLoading = false;
            }
        }
    }

    private void ApplyIndex(TimeLapseIndex index)
    {
        _isApplyingIndex = true;
        try
        {
            Revisions = index.Revisions;
            AllLines = index.Lines;
            Lines = index.Lines;
            SelectedLine = null;
            SelectedRevision = null;
            SelectedChange = string.Empty;
            if (index.Revisions.Count > 0)
            {
                ContentRangeStart = index.Revisions[0].Revision;
                ContentRangeEnd = index.Revisions[^1].Revision;
            }
            else
            {
                ContentRangeStart = 0;
                ContentRangeEnd = 0;
            }
        }
        finally
        {
            _isApplyingIndex = false;
        }

        RebuildVisibleRevisions(selectLatest: true);
    }

    private void RebuildVisibleRevisions(bool selectLatest)
    {
        int minRevision = Math.Min(ContentRangeStart, ContentRangeEnd);
        int maxRevision = Math.Max(ContentRangeStart, ContentRangeEnd);
        List<TimeLapseRevision> filtered = Revisions
            .Where(revision => revision.Revision >= minRevision && revision.Revision <= maxRevision)
            .ToList();

        TimeLapseRevision? current = SelectedRevision;
        VisibleRevisions = filtered;
        if (filtered.Count == 0)
        {
            SelectedRevisionIndex = -1;
            Lines = [];
            return;
        }

        int nextIndex = selectLatest
            ? filtered.Count - 1
            : filtered.FindIndex(revision => current != null && revision.Revision == current.Revision);
        if (nextIndex < 0)
        {
            nextIndex = Math.Clamp(SelectedRevisionIndex, 0, filtered.Count - 1);
        }

        if (SelectedRevisionIndex == nextIndex)
        {
            SelectRevision(filtered[nextIndex]);
        }
        else
        {
            SelectedRevisionIndex = nextIndex;
        }
    }

    private void SelectRevision(TimeLapseRevision revision)
    {
        if (SelectedRevision != null && string.Equals(SelectedRevision.RevisionSpec, revision.RevisionSpec, StringComparison.Ordinal))
        {
            return;
        }

        SelectedRevision = revision;
        Lines = FilterLinesForRevision(AllLines, revision.Change);
        SelectedLine = null;
        SelectedChange = revision.Change > 0
            ? revision.Change.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        StatusText = $"Selected {revision.RevisionSpec}.";
    }

    public void SelectLineNumber(int lineNumber)
    {
        if (lineNumber < 1 || lineNumber > Lines.Count)
        {
            return;
        }

        SelectedLine = Lines[lineNumber - 1];
    }

    public string GetTooltipForLine(int lineNumber)
    {
        if (lineNumber < 1 || lineNumber > Lines.Count)
        {
            return string.Empty;
        }

        TimeLapseLine line = Lines[lineNumber - 1];
        string submitted = line.SubmittedAt.HasValue
            ? line.SubmittedAt.Value.ToString("g", CultureInfo.CurrentCulture)
            : "Unknown date";

        return string.IsNullOrWhiteSpace(line.User)
            ? $"Change {line.Change}\n{submitted}"
            : $"Change {line.Change}\n{line.User}  {submitted}";
    }

    private void RaiseSelectedRevisionPropertiesChanged()
    {
        this.RaisePropertyChanged(nameof(RevisionText));
        this.RaisePropertyChanged(nameof(SubmittedText));
        this.RaisePropertyChanged(nameof(ChangelistText));
        this.RaisePropertyChanged(nameof(FileSizeText));
        this.RaisePropertyChanged(nameof(DescriptionText));
        this.RaisePropertyChanged(nameof(SelectedUser));
        this.RaisePropertyChanged(nameof(SelectedClient));
        this.RaisePropertyChanged(nameof(SelectedAction));
        this.RaisePropertyChanged(nameof(SelectedFileType));
        this.RaisePropertyChanged(nameof(HasRevision));
        this.RaisePropertyChanged(nameof(HasSelectedUser));
        this.RaisePropertyChanged(nameof(HasSubmitted));
        this.RaisePropertyChanged(nameof(HasChangelist));
        this.RaisePropertyChanged(nameof(HasClient));
        this.RaisePropertyChanged(nameof(HasAction));
        this.RaisePropertyChanged(nameof(HasFileType));
        this.RaisePropertyChanged(nameof(HasFileSize));
        this.RaisePropertyChanged(nameof(HasDescription));
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes <= 0)
        {
            return string.Empty;
        }

        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024d && unit < units.Length - 1)
        {
            value /= 1024d;
            unit++;
        }

        return $"{value:0.#} {units[unit]}";
    }

    internal static IReadOnlyList<TimeLapseLine> FilterLinesForRevision(
        IReadOnlyList<TimeLapseLine> lines,
        long selectedChange)
    {
        if (selectedChange <= 0 || lines.Count == 0)
        {
            return lines;
        }

        var visibleLines = new List<TimeLapseLine>(lines.Count);
        foreach (TimeLapseLine line in lines)
        {
            if (IsLineVisibleAtChange(line, selectedChange))
            {
                visibleLines.Add(line);
            }
        }

        return visibleLines;
    }

    private static bool IsLineVisibleAtChange(TimeLapseLine line, long selectedChange)
    {
        long lowerChange = line.LowerChange > 0 ? line.LowerChange : ParseChange(line.Change);
        long upperChange = line.UpperChange > 0 ? line.UpperChange : long.MaxValue;

        if (lowerChange > selectedChange)
        {
            return false;
        }

        if (line.IsDeleted && upperChange != long.MaxValue)
        {
            return selectedChange < upperChange;
        }

        return selectedChange <= upperChange;
    }

    private static long ParseChange(string change) =>
        long.TryParse(change, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed)
            ? parsed
            : 0;
}
