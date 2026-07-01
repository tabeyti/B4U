using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// ViewModel for the Get Revision dialog, allowing users to sync files to a specific revision.
/// </summary>
public partial class GetRevisionDialogViewModel : DialogViewModelBase
{
    private readonly PerforceService _perforceService;

    /// <summary>
    /// Target paths to sync.
    /// </summary>
    [Reactive] private IReadOnlyList<string> _targetPaths = Array.Empty<string>();

    /// <summary>
    /// Whether this dialog was opened from history view (shows "Only files in changelist" option).
    /// </summary>
    [Reactive] private bool _isFromHistory;

    /// <summary>
    /// Pre-filled changelist ID when opened from history.
    /// </summary>
    [Reactive] private string? _historyChangeId;

    /// <summary>
    /// Selected revision specifier type.
    /// </summary>
    [Reactive] private RevisionSpecifierType _specifierType = RevisionSpecifierType.Head;

    /// <summary>
    /// Changelist number for changelist-based sync.
    /// </summary>
    [Reactive] private string _changelistNumber = string.Empty;

    /// <summary>
    /// Revision number for revision-based sync.
    /// </summary>
    [Reactive] private string _revisionNumber = string.Empty;

    /// <summary>
    /// Force operation - replace file even if already at specified revision.
    /// </summary>
    [Reactive] private bool _forceOperation;

    /// <summary>
    /// Safe update - don't overwrite files changed without checkout.
    /// </summary>
    [Reactive] private bool _safeUpdate = true;

    /// <summary>
    /// Only sync files listed in the history changelist.
    /// </summary>
    [Reactive] private bool _onlyFilesInChangelist;

    /// <summary>
    /// Whether preview is currently loading.
    /// </summary>
    [Reactive] private bool _isPreviewLoading;

    /// <summary>
    /// Whether preview results are available.
    /// </summary>
    [Reactive] private bool _hasPreviewResults;

    /// <summary>
    /// Gets the reusable flat file-grid adapter for sync preview rows.
    /// </summary>
    public FlatFileGridAdapter<SyncPreviewItem> PreviewGrid { get; }

    /// <summary>
    /// Gets a value indicating whether the preview placeholder should be shown.
    /// </summary>
    public bool IsPreviewEmptyStateVisible => !HasPreviewResults && !IsPreviewLoading;

    /// <summary>
    /// The resulting sync options when dialog is confirmed.
    /// </summary>
    public SyncOptions? ResultOptions { get; private set; }

    /// <summary>
    /// The resulting revision specifier when dialog is confirmed.
    /// </summary>
    public string? ResultRevision { get; private set; }

    public GetRevisionDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService)
        : base(logger, notificationService)
    {
        _perforceService = perforceService;
        PreviewGrid = new FlatFileGridAdapter<SyncPreviewItem>(
            "Sync Preview",
            ConfigurePreviewGridSource,
            static item => item.DepotFile,
            static item => item.Action,
            getSearchText: static item =>
            [
                item.DepotFile,
                item.FileName,
                item.Action,
                item.RevisionDisplay,
                item.FileSizeDisplay
            ])
        {
            TextFilterWatermark = "Filter by file path or action",
            ActionFilterGroupName = "GetRevisionDialogActionFilter",
            ShowTypeFilter = false,
            ShowActionFilter = false,
            ShowNameOnlyToggle = true,
            EnableFileContextMenu = false,
            EnableDiffOnDoubleTap = false,
            PageSizeOptions = "25, 50, 100, 250, 1000"
        };

        // When specifier type changes to Changelist and we have a history change ID, pre-fill it
        this.WhenAnyValue(x => x.SpecifierType, x => x.HistoryChangeId)
            .Where(x => x.Item1 == RevisionSpecifierType.Changelist && !string.IsNullOrEmpty(x.Item2))
            .Subscribe(x =>
            {
                if (string.IsNullOrEmpty(ChangelistNumber))
                {
                    ChangelistNumber = x.Item2!;
                }
            });

        this.WhenAnyValue(x => x.IsPreviewLoading)
            .Subscribe(isLoading =>
            {
                PreviewGrid.IsLoading = isLoading;
                this.RaisePropertyChanged(nameof(IsPreviewEmptyStateVisible));
            });

        this.WhenAnyValue(x => x.HasPreviewResults)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(IsPreviewEmptyStateVisible)));
    }

    /// <summary>
    /// Initialize the dialog with target paths and context.
    /// </summary>
    public void Initialize(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null)
    {
        TargetPaths = paths;
        IsFromHistory = isFromHistory;
        HistoryChangeId = historyChangeId;

        if (isFromHistory && !string.IsNullOrEmpty(historyChangeId))
        {
            SpecifierType = RevisionSpecifierType.Changelist;
            ChangelistNumber = historyChangeId;
        }
    }

    [ReactiveCommand]
    private async Task Preview()
    {
        if (TargetPaths.Count == 0)
        {
            return;
        }

        IsPreviewLoading = true;
        PreviewGrid.Clear();
        HasPreviewResults = false;

        try
        {
            string revision = BuildRevisionSpecifier();
            SyncPreviewSummary summary = await _perforceService.GetSyncPreviewSummaryAsync(
                TargetPaths,
                revision,
                new SyncOptions
                {
                    Force = ForceOperation,
                    SafeUpdate = SafeUpdate,
                    ChangelistFilter = OnlyFilesInChangelist ? HistoryChangeId : null
                });

            IReadOnlyList<SyncPreviewItem> previewItems = summary.Records
                .Select(static record => new SyncPreviewItem
                {
                    DepotFile = record.DepotFile,
                    Action = record.Action,
                    Revision = record.Rev,
                    FileSize = record.FileSize
                })
                .ToList();

            PreviewGrid.ReplaceItems(previewItems);
            HasPreviewResults = previewItems.Count > 0;

            if (!HasPreviewResults)
            {
                await _notificationService.NotifyInfo("No files to sync - workspace is up to date.");
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to preview sync");
            await _notificationService.NotifyError(ex, "Failed to preview sync");
        }
        finally
        {
            IsPreviewLoading = false;
        }
    }

    protected override Task<bool> ValidateAsync()
    {
        // Validate based on specifier type
        switch (SpecifierType)
        {
            case RevisionSpecifierType.Changelist:
                if (string.IsNullOrWhiteSpace(ChangelistNumber) || !int.TryParse(ChangelistNumber, out _))
                {
                    _notificationService.NotifyWarning("Please enter a valid changelist number.");
                    return Task.FromResult(false);
                }
                break;

            case RevisionSpecifierType.Revision:
                if (string.IsNullOrWhiteSpace(RevisionNumber) || !int.TryParse(RevisionNumber, out _))
                {
                    _notificationService.NotifyWarning("Please enter a valid revision number.");
                    return Task.FromResult(false);
                }
                break;
        }

        return Task.FromResult(true);
    }

    protected override async Task<bool> OnOKAsync()
    {
        if (!await ValidateAsync())
        {
            return false;
        }

        // Build result options
        ResultOptions = new SyncOptions
        {
            Force = ForceOperation,
            SafeUpdate = SafeUpdate,
            ChangelistFilter = OnlyFilesInChangelist ? HistoryChangeId : null
        };

        ResultRevision = BuildRevisionSpecifier();

        return await base.OnOKAsync();
    }

    private string BuildRevisionSpecifier() => SpecifierType switch
    {
        RevisionSpecifierType.Head => "#head",
        RevisionSpecifierType.Changelist => $"@{ChangelistNumber}",
        RevisionSpecifierType.Revision => $"#{RevisionNumber}",
        _ => "#head"
    };

    private static void ConfigurePreviewGridSource(FlatTreeDataGridSource<SyncPreviewItem> source)
    {
        source.Columns.Add(new TemplateColumn<SyncPreviewItem>(
            "Action",
            "ActionCell",
            width: new GridLength(84),
            options: new TemplateColumnOptions<SyncPreviewItem>
            {
                CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Action, y?.Action),
                CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Action, x?.Action)
            }));
        source.Columns.Add(new TemplateColumn<SyncPreviewItem>(
            "Depot File",
            "PathCell",
            width: new GridLength(1, GridUnitType.Star),
            options: new TemplateColumnOptions<SyncPreviewItem>
            {
                CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.DepotFile, y?.DepotFile),
                CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.DepotFile, x?.DepotFile)
            }));
        source.Columns.Add(new TextColumn<SyncPreviewItem, string>(
            "Rev",
            static x => x.RevisionDisplay,
            width: new GridLength(72),
            options: new TextColumnOptions<SyncPreviewItem>
            {
                CompareAscending = static (x, y) => x?.Revision.CompareTo(y?.Revision ?? 0) ?? 0,
                CompareDescending = static (x, y) => y?.Revision.CompareTo(x?.Revision ?? 0) ?? 0
            }));
        source.Columns.Add(new TextColumn<SyncPreviewItem, string>(
            "Size",
            static x => x.FileSizeDisplay,
            width: new GridLength(96),
            options: new TextColumnOptions<SyncPreviewItem>
            {
                CompareAscending = static (x, y) => x?.FileSize.CompareTo(y?.FileSize ?? 0) ?? 0,
                CompareDescending = static (x, y) => y?.FileSize.CompareTo(x?.FileSize ?? 0) ?? 0
            }));
    }

}

/// <summary>
/// Type of revision specifier for sync operations.
/// </summary>
public enum RevisionSpecifierType
{
    /// <summary>
    /// Sync to head (latest) revision.
    /// </summary>
    Head,

    /// <summary>
    /// Sync to a specific changelist.
    /// </summary>
    Changelist,

    /// <summary>
    /// Sync to a specific revision number.
    /// </summary>
    Revision
}

/// <summary>
/// Preview item showing a file that would be synced.
/// </summary>
public class SyncPreviewItem
{
    public string DepotFile { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public int Revision { get; set; }
    public long FileSize { get; set; }

    public string FileSizeDisplay => FormatFileSize(FileSize);
    public string RevisionDisplay => $"#{Revision}";
    public string FileName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DepotFile))
            {
                return string.Empty;
            }

            string normalized = DepotFile.Replace('\\', '/');
            int lastSlash = normalized.LastIndexOf('/');
            return lastSlash >= 0 && lastSlash < normalized.Length - 1
                ? normalized[(lastSlash + 1)..]
                : normalized;
        }
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F1} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
    }
}

/// <summary>
/// Result from the Get Revision dialog.
/// </summary>
public class GetRevisionDialogResult
{
    /// <summary>
    /// Whether the dialog was confirmed (OK pressed).
    /// </summary>
    public bool Confirmed { get; set; }

    /// <summary>
    /// The revision specifier string (e.g., "#head", "@12345", "#5").
    /// </summary>
    public string? Revision { get; set; }

    /// <summary>
    /// Sync options selected by the user.
    /// </summary>
    public SyncOptions? Options { get; set; }

    /// <summary>
    /// Target paths to sync.
    /// </summary>
    public IReadOnlyList<string> Paths { get; set; } = Array.Empty<string>();
}
