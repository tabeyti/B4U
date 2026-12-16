using Avalonia.Threading;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools.Pending;

/// <summary>
/// ViewModel for the right-hand changelist details panel in the Pending view.
/// Manages description editing, opened/shelved files grids, and Swarm integration.
/// </summary>
public partial class PendingChangeDetailsViewModel : ViewModelBase
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly ISwarmService _swarmService;
    private readonly IToolNavigationService _toolNavigationService;

    // The currently selected changelist (set by parent PendingViewModel)
    [Reactive] private PendingChangeViewModel? _selectedChange;

    // Editable description support
    [Reactive] private string _editableDescription = string.Empty;
    [Reactive] private string _originalDescription = string.Empty;
    [Reactive] private bool _isDescriptionDirty;
    [Reactive] private bool _isSavingDescription;
    [Reactive] private bool _isDescriptionEditMode;
    [Reactive] private bool _isDescriptionPreviewMode;

    // Panel visibility
    [Reactive] private bool _showDescriptionPanel;
    [Reactive] private bool _isDetailsSectionVisible = true;
    [Reactive] private string _detailsSectionRowHeight = "*";
    [Reactive] private double _detailsSectionMinHeight = 96;
    [Reactive] private bool _showShelvedGrid = true;
    [Reactive] private bool _showOpenedFilesGrid = true;
    [Reactive] private string _openedFilesSectionRowHeight = "*";
    [Reactive] private string _shelvedFilesSectionRowHeight = "*";
    [Reactive] private string _filesSectionRowHeight = "*";
    [Reactive] private double _openedFilesSectionMinHeight = 150;
    [Reactive] private double _shelvedFilesSectionMinHeight = 150;
    [Reactive] private double _filesSectionMinHeight = 300;
    [Reactive] private bool _showDetailsFilesSplitter = true;
    [Reactive] private bool _showFileSectionSplitter = true;
    [Reactive] private bool _isDetailsLoading;

    // Whether viewing another user's changes (affects UI visibility)
    [Reactive] private bool _isViewingOtherUser;
    private int _activeChangeLoadVersion;
    private const double CollapsedFileSectionHeaderMinHeight = 32;
    private const double SectionSplitterHeight = 8;
    private const double DescriptionWithMetadataMinHeight = 200;

    /// <summary>Minimum height required by the visible sections before the details pane scrolls.</summary>
    [Reactive] private double _panelMinHeight;

    /// <summary>
    /// Parent Pending tool that owns this details panel.
    /// Used to reuse the existing changelist context menu actions.
    /// </summary>
    internal PendingViewModel? ParentViewModel { get; private set; }

    /// <summary>
    /// Grid for opened files in the selected changelist.
    /// </summary>
    public OpenedFilesGridViewModel OpenedFilesGrid { get; }

    /// <summary>
    /// Grid for shelved files in the selected changelist.
    /// </summary>
    public ShelvedFilesGridViewModel ShelvedFilesGrid { get; }

    public PendingChangeDetailsViewModel(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        ISwarmService swarmService,
        IToolNavigationService toolNavigationService,
        OpenedFilesGridViewModel openedFilesGridViewModel,
        ShelvedFilesGridViewModel shelvedFilesGridViewModel)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _swarmService = swarmService;
        _toolNavigationService = toolNavigationService;
        OpenedFilesGrid = openedFilesGridViewModel;
        ShelvedFilesGrid = shelvedFilesGridViewModel;

        // React to selected change updates
        this.WhenAnyValue(vm => vm.SelectedChange).Subscribe(change =>
        {
            bool isDefault = change?.IsDefaultChangelist == true;
            ShowDescriptionPanel = change != null && !isDefault;
            ShowShelvedGrid = !isDefault;
            UpdateSectionLayout();

            if (change != null)
            {
                // Sync editable description when selection changes
                OriginalDescription = change.Description ?? string.Empty;
                EditableDescription = OriginalDescription;
                IsDescriptionDirty = false;
                IsDescriptionEditMode = false;
                IsDescriptionPreviewMode = false;
                OpenedFilesGrid.Clear();
                ShelvedFilesGrid.Clear();
                BeginActiveChangeRefresh();
            }
            else
            {
                CancelActiveChangeRefresh();
                OpenedFilesGrid.Clear();
                ShelvedFilesGrid.Clear();
            }
        });

        // Track dirty state when editable description changes
        this.WhenAnyValue(vm => vm.EditableDescription)
            .Subscribe(desc => IsDescriptionDirty = desc != OriginalDescription);

        this.WhenAnyValue(vm => vm.OpenedFilesGrid.IsContentVisible, vm => vm.ShowOpenedFilesGrid)
            .Subscribe(_ => UpdateSectionLayout());

        this.WhenAnyValue(vm => vm.ShelvedFilesGrid.IsContentVisible, vm => vm.ShowShelvedGrid)
            .Subscribe(_ => UpdateSectionLayout());

        this.WhenAnyValue(vm => vm.ShowDescriptionPanel, vm => vm.IsDetailsSectionVisible)
            .Subscribe(_ => UpdateSectionLayout());
    }

    /// <summary>
    /// Updates the selected change from the parent PendingViewModel.
    /// </summary>
    public void SetSelectedChange(PendingChangeViewModel? change)
    {
        SelectedChange = change;
    }

    /// <summary>
    /// Attaches the owning Pending tool view model.
    /// </summary>
    /// <param name="parentViewModel">The parent Pending tool view model.</param>
    internal void SetParentViewModel(PendingViewModel parentViewModel)
    {
        ParentViewModel = parentViewModel;
    }

    /// <summary>
    /// Updates the IsViewingOtherUser flag from the parent.
    /// </summary>
    public void SetIsViewingOtherUser(bool isViewingOther)
    {
        IsViewingOtherUser = isViewingOther;
        ShowOpenedFilesGrid = !isViewingOther;
        UpdateSectionLayout();
    }

    /// <summary>
    /// Clears all details panel state.
    /// </summary>
    public void Clear()
    {
        CancelActiveChangeRefresh();
        SelectedChange = null;
        OpenedFilesGrid.Clear();
        ShelvedFilesGrid.Clear();
        EditableDescription = string.Empty;
        OriginalDescription = string.Empty;
        IsDescriptionDirty = false;
        IsDescriptionEditMode = false;
        ShowDescriptionPanel = false;
        IsDetailsSectionVisible = true;
        UpdateSectionLayout();
    }

    /// <summary>
    /// Resets all state for connection changes.
    /// </summary>
    public void ResetForConnectionChange()
    {
        CancelActiveChangeRefresh();
        SelectedChange = null;
        OpenedFilesGrid.Clear();
        ShelvedFilesGrid.Clear();
        EditableDescription = string.Empty;
        OriginalDescription = string.Empty;
        IsDescriptionDirty = false;
        IsDescriptionEditMode = false;
        IsSavingDescription = false;
        ShowDescriptionPanel = false;
        IsDetailsSectionVisible = true;
        ShowShelvedGrid = true;
        ShowOpenedFilesGrid = true;
        IsViewingOtherUser = false;
        UpdateSectionLayout();
    }

    private void UpdateSectionLayout()
    {
        bool openedBodyVisible = ShowOpenedFilesGrid && OpenedFilesGrid.IsContentVisible;
        bool shelvedBodyVisible = ShowShelvedGrid && ShelvedFilesGrid.IsContentVisible;
        bool detailsBodyVisible = ShowDescriptionPanel && IsDetailsSectionVisible;

        DetailsSectionRowHeight = detailsBodyVisible ? "*" : "Auto";
        DetailsSectionMinHeight = detailsBodyVisible ? 96 : 0;
        OpenedFilesSectionRowHeight = openedBodyVisible ? "*" : "Auto";
        ShelvedFilesSectionRowHeight = shelvedBodyVisible ? "*" : "Auto";
        FilesSectionRowHeight = openedBodyVisible || shelvedBodyVisible ? "*" : "Auto";
        OpenedFilesSectionMinHeight = openedBodyVisible ? 150 : 0;
        ShelvedFilesSectionMinHeight = shelvedBodyVisible ? 150 : 0;
        FilesSectionMinHeight = GetFileSectionMinHeight(openedBodyVisible, shelvedBodyVisible);
        ShowDetailsFilesSplitter = detailsBodyVisible && (openedBodyVisible || shelvedBodyVisible);
        ShowFileSectionSplitter = openedBodyVisible && shelvedBodyVisible;
        PanelMinHeight = FilesSectionMinHeight
            + (ShowDescriptionPanel ? CollapsedFileSectionHeaderMinHeight : 0)
            + (detailsBodyVisible ? DescriptionWithMetadataMinHeight : 0)
            + (ShowDetailsFilesSplitter ? SectionSplitterHeight : 0)
            + (ShowFileSectionSplitter ? SectionSplitterHeight : 0);
    }

    private double GetFileSectionMinHeight(bool openedBodyVisible, bool shelvedBodyVisible)
    {
        double minHeight = 0;

        if (ShowOpenedFilesGrid)
        {
            minHeight += openedBodyVisible
                ? OpenedFilesSectionMinHeight
                : CollapsedFileSectionHeaderMinHeight;
        }

        if (ShowShelvedGrid)
        {
            minHeight += shelvedBodyVisible
                ? ShelvedFilesSectionMinHeight
                : CollapsedFileSectionHeaderMinHeight;
        }

        return minHeight;
    }

    /// <summary>
    /// Refreshes the opened/shelved files for the currently selected change.
    /// </summary>
    public void RefreshActiveChange()
    {
        if (SelectedChange != null)
        {
            BeginActiveChangeRefresh(preserveGridSelection: true);
        }
    }

    private void BeginActiveChangeRefresh(bool preserveGridSelection = false)
    {
        if (SelectedChange == null)
        {
            return;
        }

        List<string> openedSelectionKeys = preserveGridSelection
            ? OpenedFilesGrid.CaptureSelectionKeys()
            : [];
        List<string> shelvedSelectionKeys = preserveGridSelection
            ? ShelvedFilesGrid.CaptureSelectionKeys()
            : [];

        int loadVersion = Interlocked.Increment(ref _activeChangeLoadVersion);
        PrepareActiveChangeRefresh();
        _ = UpdateActiveChangeAsync(SelectedChange.Change, loadVersion, openedSelectionKeys, shelvedSelectionKeys);
    }

    private void PrepareActiveChangeRefresh()
    {
        IsDetailsLoading = true;
        OpenedFilesGrid.IsLoading = true;
        ShelvedFilesGrid.IsLoading = true;
    }

    private void CancelActiveChangeRefresh()
    {
        Interlocked.Increment(ref _activeChangeLoadVersion);
        IsDetailsLoading = false;
        OpenedFilesGrid.IsLoading = false;
        ShelvedFilesGrid.IsLoading = false;
    }

    private bool IsCurrentActiveChangeLoad(string changeId, int loadVersion)
    {
        return loadVersion == Volatile.Read(ref _activeChangeLoadVersion)
            && string.Equals(changeId, SelectedChange?.Change, StringComparison.Ordinal);
    }

    private async Task UpdateActiveChangeAsync(
        string cachedChange,
        int loadVersion,
        IReadOnlyCollection<string> openedSelectionKeys,
        IReadOnlyCollection<string> shelvedSelectionKeys)
    {
        try
        {
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Refresh CL {cachedChange} Details");
            // Use fstat -Rco to get opened files with full metadata 
            // This gives us headRev/haveRev to detect out-of-date files without a separate call
            var openedFilesTask = _perforceService.GetOpenedFilesInChangeAsync(cachedChange);
            var shelvedFilesTask = _perforceService.FilesShelvedInChangeAsync(cachedChange);
            var unresolvedTask = _perforceService.GetUnresolvedFilesInChangeAsync(cachedChange);
            await Task.WhenAll(openedFilesTask, shelvedFilesTask, unresolvedTask);

            if (!IsCurrentActiveChangeLoad(cachedChange, loadVersion))
            {
                return;
            }

            var openedFstatRecords = openedFilesTask.Result;
            var shelvedFiles = shelvedFilesTask.Result;
            var unresolvedFiles = unresolvedTask.Result;
            if (openedFstatRecords == null || shelvedFiles == null)
            {
                return;
            }

            // Build lookup for unresolved files
            HashSet<string> unresolvedDepotFiles = unresolvedFiles
                .Where(record => !string.IsNullOrWhiteSpace(record.DepotFile))
                .Select(record => record.DepotFile)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Create view models from fstat records, deriving out-of-date from headRev > haveRev
            List<PendingFileViewModel> openedViewModels = openedFstatRecords.Select(fstat =>
            {
                var vm = new PendingFileViewModel
                {
                    DepotFile = fstat.DepotFile,
                    Action = fstat.Action,
                    Type = fstat.HeadType,
                    Change = cachedChange,
                    ClientFile = fstat.ClientFile,
                    LocalPath = fstat.Path,
                    BaseRevision = fstat.HaveRev,
                    HeadRevision = fstat.HeadRev,
                    IsShelved = false
                };

                // Set unresolved status
                if (unresolvedDepotFiles.Contains(fstat.DepotFile))
                {
                    vm.IsUnresolved = true;
                }

                // Derive out-of-date from headRev > haveRev (no separate P4 call needed)
                if (fstat.HeadRev > fstat.HaveRev)
                {
                    vm.IsOutOfDate = true;
                }

                return vm;
            }).ToList();

            OpenedFilesGrid.Update(openedViewModels, openedSelectionKeys);
            ShelvedFilesGrid.Update(
                shelvedFiles.Select(sf => new PendingFileViewModel(sf, cachedChange, true)).ToList(),
                shelvedSelectionKeys);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed loading opened/shelved files for CL {Change}", cachedChange);
        }
        finally
        {
            if (IsCurrentActiveChangeLoad(cachedChange, loadVersion))
            {
                IsDetailsLoading = false;
                OpenedFilesGrid.IsLoading = false;
                ShelvedFilesGrid.IsLoading = false;
            }
        }
    }

    #region Description Editing Commands

    [ReactiveCommand]
    public void BeginDescriptionEdit()
    {
        if (SelectedChange == null || IsSavingDescription)
        {
            return;
        }

        EditableDescription = SelectedChange.Description ?? string.Empty;
        OriginalDescription = EditableDescription;
        IsDescriptionEditMode = true;
        IsDescriptionPreviewMode = false;
    }

    [ReactiveCommand]
    public void ToggleDescriptionPreview()
    {
        IsDescriptionPreviewMode = !IsDescriptionPreviewMode;
    }

    [ReactiveCommand]
    public async Task SaveDescription()
    {
        if (SelectedChange == null || !IsDescriptionDirty || IsSavingDescription) return;

        IsSavingDescription = true;
        try
        {
            var changeId = SelectedChange.Change;
            using IDisposable commandGroup = _perforceService.BeginCommandGroup($"Update CL {changeId} Description");
            await _perforceService.UpdateChangeDescriptionAsync(changeId, EditableDescription);

            // Update the local state
            SelectedChange.Description = EditableDescription;
            OriginalDescription = EditableDescription;
            IsDescriptionDirty = false;
            IsDescriptionEditMode = false;

            // Refresh the change info from server to ensure cache is up to date
            await RefreshChangeAsync(changeId);

            _logger.Information("Updated description for change {ChangeId}", changeId);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save description for change {ChangeId}", SelectedChange.Change);
            await _notificationService.NotifyError(ex, "Failed to save description");
        }
        finally
        {
            IsSavingDescription = false;
            IsDescriptionPreviewMode = false;
        }
    }

    [ReactiveCommand]
    public void CancelDescriptionEdit()
    {
        EditableDescription = OriginalDescription;
        IsDescriptionDirty = false;
        IsDescriptionEditMode = false;
        IsDescriptionPreviewMode = false;
    }

    private async Task RefreshChangeAsync(string changeId)
    {
        try
        {
            var changes = await _perforceService.GetPendingChangesIncludingDefaultAsync();
            var updatedChange = changes.FirstOrDefault(c => c.Change == changeId);
            if (updatedChange != null && SelectedChange != null)
            {
                SelectedChange.UpdateFrom(updatedChange);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh change {ChangeId} after save", changeId);
        }
    }

    #endregion

    #region Swarm Commands

    /// <summary>
    /// Opens the Swarm review page for the selected change in the browser.
    /// </summary>
    [ReactiveCommand]
    public async Task OpenSwarmReview()
    {
        if (SelectedChange == null || !SelectedChange.HasSwarmReview || SelectedChange.SwarmReviewId <= 0)
        {
            await _notificationService.NotifyWarning("No code review is associated with this changelist.", "Open Review");
            return;
        }

        if (!_swarmService.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured.", "Open Review");
            return;
        }

        await _toolNavigationService.OpenReviewAsync(SelectedChange.SwarmReviewId);
    }

    /// <summary>
    /// Opens the Swarm change page for the selected change in the browser.
    /// Shows shelved files in Swarm.
    /// </summary>
    [ReactiveCommand]
    public async Task OpenSwarmChange()
    {
        if (SelectedChange == null)
        {
            return;
        }

        if (!_swarmService.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured.", "Open Change");
            return;
        }

        _swarmService.OpenChangeInBrowser(SelectedChange.Change);
    }

    #endregion

    #region Navigation Commands

    /// <summary>
    /// Shows the selected change's author in the Users tool.
    /// </summary>
    [ReactiveCommand]
    public async Task ShowCreatedByInUsers(string? userName)
    {
        string? targetUser = string.IsNullOrWhiteSpace(userName)
            ? SelectedChange?.Author
            : userName;

        if (string.IsNullOrWhiteSpace(targetUser))
        {
            await _notificationService.NotifyWarning("No author specified.", "Show User");
            return;
        }

        await _toolNavigationService.ShowUserInUsersAsync(targetUser);
    }

    /// <summary>
    /// Shows the selected change's workspace details in a dialog.
    /// </summary>
    [ReactiveCommand]
    public async Task ShowWorkspaceDetails()
    {
        var workspace = SelectedChange?.ChangeRecord?.Client;
        if (string.IsNullOrWhiteSpace(workspace))
        {
            await _notificationService.NotifyWarning("No workspace specified.", "Workspace");
            return;
        }

        await _toolNavigationService.ShowWorkspaceDetailsAsync(workspace);
    }

    #endregion
}
