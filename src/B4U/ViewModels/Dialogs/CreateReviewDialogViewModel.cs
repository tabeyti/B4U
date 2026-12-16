using Avalonia.Threading;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using DynamicData;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Represents a file that can be included in a Swarm review.
/// </summary>
public partial class ReviewFileItem : ReactiveObject
{
    [Reactive] private bool _isSelected = true;
    [Reactive] private string _depotFile = string.Empty;
    [Reactive] private string _action = string.Empty;
    [Reactive] private string _fileType = string.Empty;
    [Reactive] private bool _hasShelvedVersion;
    [Reactive] private bool _willReplaceShelved;

    public ReviewFileItem(string depotFile, string action, string fileType, bool hasShelvedVersion = false)
    {
        DepotFile = depotFile;
        Action = action;
        FileType = fileType;
        HasShelvedVersion = hasShelvedVersion;
        WillReplaceShelved = hasShelvedVersion;
    }
}

/// <summary>
/// Represents a reviewer that can be added to a review.
/// </summary>
public partial class ReviewerItem : ReactiveObject
{
    [Reactive] private string _user = string.Empty;
    [Reactive] private string _fullName = string.Empty;
    [Reactive] private bool _isRequired;

    public ReviewerItem(string user, string fullName = "", bool isRequired = false)
    {
        User = user;
        FullName = string.IsNullOrEmpty(fullName) ? user : fullName;
        IsRequired = isRequired;
    }
}

/// <summary>
/// View model for the two-step Swarm review creation dialog.
/// Step 1: Review contents (files, shelf options)
/// Step 2: Review metadata (description, reviewers, options)
/// </summary>
public partial class CreateReviewDialogViewModel : DialogViewModelBase, IFlatFileGridViewModel
{
    private readonly PerforceService _perforceService;
    private readonly ISwarmService _swarmService;
    private readonly IToolNavigationService _toolNavigationService;
    private const string AllTypesOption = "All";

    #region Step Navigation

    [Reactive] private int _currentStep = 1;
    [Reactive] private bool _isStep1 = true;
    [Reactive] private bool _isStep2;

    public bool CanGoBack => CurrentStep > 1;
    public bool CanGoNext => CurrentStep < 2;
    public bool IsLastStep => CurrentStep == 2;

    #endregion

    #region Step 1 - Review Contents

    [Reactive] private string _changeId = string.Empty;
    [Reactive] private string _changeDescription = string.Empty;
    [Reactive] private string _workspace = string.Empty;

    // All files (unfiltered)
    private readonly List<ReviewFileItem> _allOpenedFiles = new();

    // Filtered/paginated views
    public ObservableCollection<ReviewFileItem> OpenedFiles { get; } = new();
    public ObservableCollection<string> TypeOptions { get; } = [];
    public FlatTreeDataGridSource<ReviewFileItem> OpenedFilesSource { get; }

    // File filtering
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private string _actionFilter = ActionType.All.ToString();
    [Reactive] private string _typeFilter = AllTypesOption;

    // Pagination for opened files
    [Reactive] private int _currentPage = 1;
    [Reactive] private int _totalPages = 1;
    [Reactive] private int _pageSize = 50;
    [Reactive] private int _totalOpenedFilesCount;
    [Reactive] private int _totalCount;
    [Reactive] private string _resultTotals = string.Empty;

    [Reactive] private bool _hasOpenedFiles;
    
    // Shelved file count for conflict detection
    private int _shelvedFilesCount;
    [Reactive] private bool _hasConflicts;
    [Reactive] private string _conflictMessage = string.Empty;

    // Shelf options
    [Reactive] private bool _revertAfterShelve;
    [Reactive] private bool _removeFilesOpenedForAdd;
    [Reactive] private bool _dontShelveUnchanged;
    [Reactive] private bool _makeShelfGloballyAccessible = true;
    [Reactive] private bool _supportsGlobalShelfPromotion;
    [Reactive] private bool _openAssociatedReview = true;

    #endregion

    #region Step 2 - Review Metadata

    [Reactive] private string _reviewDescription = string.Empty;

    public ObservableCollection<ReviewerItem> Reviewers { get; } = new();
    public ObservableCollection<string> AvailableUsers { get; } = new();

    [Reactive] private string _reviewerSearchText = string.Empty;
    [Reactive] private string? _selectedUserToAdd;

    #endregion

    #region Loading State

    [Reactive] private bool _isLoadingFiles;
    [Reactive] private bool _isLoadingUsers;
    [Reactive] private bool _isCreatingReview;

    #endregion

    public string HeaderText => "Files To Be Shelved For Review";
    public string LoadingMessage => "Loading files...";
    public string TextFilterWatermark => "Filter files by path or action...";
    public string ActionFilterGroupName => "CreateReviewActionFilters";
    public bool ShowTypeFilter => true;
    public bool ShowActionFilter => true;
    public bool ShowNameOnlyToggle => false;
    public bool ShowFileNameOnly { get; set; }
    public bool ShowResultTotals => true;
    public bool CanUserSortColumns => true;
    public bool EnableSmoothScroll => true;
    public bool EnableFileContextMenu => false;
    public bool EnableDiffOnDoubleTap => false;
    public bool EnableDragDrop => false;
    public bool EnableDropTarget => false;
    public string DragDropControlId => string.Empty;
    public string DropTargetAcceptedTypes => string.Empty;
    public string PageSizeOptions => "10, 20, 50, 100";
    public bool IsLoading => IsLoadingFiles;
    public ITreeDataGridSource? GridSource => OpenedFilesSource;
    public IReadOnlyList<string> AvailableTypeOptions => TypeOptions;
    public ICommand? RowDoubleTapCommand => null;
    public int FilteredOpenedFilesCount => TotalCount;
    public string FileFilter
    {
        get => TextFilter;
        set => TextFilter = value;
    }

    public CreateReviewDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService,
        ISwarmService swarmService,
        IToolNavigationService toolNavigationService)
        : base(logger, notificationService)
    {
        _perforceService = perforceService;
        _swarmService = swarmService;
        _toolNavigationService = toolNavigationService;
        TypeOptions.Add(AllTypesOption);

        OpenedFilesSource = new FlatTreeDataGridSource<ReviewFileItem>(OpenedFiles)
        {
            Columns =
            {
                new TemplateColumn<ReviewFileItem>(
                    "Include",
                    "IncludeCell",
                    width: new GridLength(70),
                    options: new TemplateColumnOptions<ReviewFileItem>
                    {
                        CompareAscending = (x, y) => (x?.IsSelected ?? false).CompareTo(y?.IsSelected ?? false),
                        CompareDescending = (x, y) => (y?.IsSelected ?? false).CompareTo(x?.IsSelected ?? false),
                    }),
                new TemplateColumn<ReviewFileItem>(
                    "Action",
                    "ActionCell",
                    width: new GridLength(80),
                    options: new TemplateColumnOptions<ReviewFileItem>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Action, y?.Action),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Action, x?.Action),
                    }),
                new TemplateColumn<ReviewFileItem>(
                    "Type",
                    "TypeCell",
                    width: new GridLength(80),
                    options: new TemplateColumnOptions<ReviewFileItem>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.FileType, y?.FileType),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.FileType, x?.FileType),
                    }),
                new TemplateColumn<ReviewFileItem>(
                    "Depot Path",
                    "PathCell",
                    width: new GridLength(1, GridUnitType.Star),
                    options: new TemplateColumnOptions<ReviewFileItem>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.DepotFile, y?.DepotFile),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.DepotFile, x?.DepotFile),
                    }),
                new TemplateColumn<ReviewFileItem>(
                    "Status",
                    "StatusCell",
                    width: new GridLength(70),
                    options: new TemplateColumnOptions<ReviewFileItem>
                    {
                        CompareAscending = (x, y) => (x?.WillReplaceShelved ?? false).CompareTo(y?.WillReplaceShelved ?? false),
                        CompareDescending = (x, y) => (y?.WillReplaceShelved ?? false).CompareTo(x?.WillReplaceShelved ?? false),
                    }),
            }
        };

        // Track step changes
        this.WhenAnyValue(x => x.CurrentStep)
            .Subscribe(step =>
            {
                IsStep1 = step == 1;
                IsStep2 = step == 2;
                this.RaisePropertyChanged(nameof(CanGoBack));
                this.RaisePropertyChanged(nameof(CanGoNext));
                this.RaisePropertyChanged(nameof(IsLastStep));
            });

        // Track file collections
        OpenedFiles.CollectionChanged += (_, _) =>
        {
            HasOpenedFiles = _allOpenedFiles.Count > 0;
            ResultTotals = $"{OpenedFiles.Count} / {TotalCount}";
        };

        // Filter files based on search text
        this.WhenAnyValue(x => x.TextFilter, x => x.ActionFilter, x => x.TypeFilter, x => x.PageSize)
            .Throttle(TimeSpan.FromMilliseconds(200))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => 
            {
                CurrentPage = 1;
                RefreshOpenedFiles();
            });

        // Filter users based on search text
        this.WhenAnyValue(x => x.ReviewerSearchText)
            .Throttle(TimeSpan.FromMilliseconds(200))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => FilterAvailableUsers());
    }

    ICommand IFlatFileGridViewModel.LoadPageCommand => LoadPageCommand;

    ICommand IFlatFileGridViewModel.ActionFilterCommand => ApplyActionFilterCommand;

    ICommand IFlatFileGridViewModel.TypeFilterCommand => ApplyTypeFilterCommand;

    [ReactiveCommand]
    private void LoadPage(int pageNumber)
    {
        CurrentPage = pageNumber;
        RefreshOpenedFiles();
    }

    [ReactiveCommand]
    private void ApplyActionFilter(string action)
    {
        ActionFilter = action;
        RefreshOpenedFiles();
    }

    [ReactiveCommand]
    private void ApplyTypeFilter(string type)
    {
        TypeFilter = type;
        RefreshOpenedFiles();
    }

    /// <summary>
    /// Initializes the dialog with changelist data.
    /// </summary>
    public async Task InitializeAsync(string changeId, string description, string workspace)
    {
        ChangeId = changeId;
        ChangeDescription = description;
        ReviewDescription = description;
        Workspace = workspace;

        await LoadServerCapabilitiesAsync();

        await LoadFilesAsync();
        await LoadUsersAsync();
    }

    private async Task LoadServerCapabilitiesAsync()
    {
        try
        {
            InfoRecord? info = await _perforceService.GetInfo().ConfigureAwait(false);
            SupportsGlobalShelfPromotion = SupportsPromotedShelves(info);
            if (!SupportsGlobalShelfPromotion)
            {
                MakeShelfGloballyAccessible = false;
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to determine server capabilities for review creation; disabling promoted shelves.");
            SupportsGlobalShelfPromotion = false;
            MakeShelfGloballyAccessible = false;
        }
    }

    private async Task LoadFilesAsync()
    {
        IsLoadingFiles = true;
        try
        {
            // Get opened files for this changelist
            var openedRecords = await _perforceService.OpenedAsync(ChangeId);
            foreach (var record in openedRecords)
            {
                _allOpenedFiles.Add(new ReviewFileItem(
                    record.DepotFile,
                    record.Action,
                    record.Type ?? "text"));
            }
            TotalOpenedFilesCount = _allOpenedFiles.Count;

            // Get shelved files for this changelist to detect conflicts
            var shelvedRecords = await _perforceService.DescribeShelvedFilesAsync(ChangeId);
            _shelvedFilesCount = shelvedRecords.Count;
            foreach (var file in shelvedRecords)
            {
                var existingOpened = _allOpenedFiles.FirstOrDefault(f => 
                    string.Equals(f.DepotFile, file.DepotFile, StringComparison.OrdinalIgnoreCase));
                
                if (existingOpened != null)
                {
                    existingOpened.HasShelvedVersion = true;
                    existingOpened.WillReplaceShelved = true;
                }
            }

            // Refresh the filtered view
            RefreshTypeOptions();
            RefreshOpenedFiles();

            // Check for conflicts
            var conflictingFiles = _allOpenedFiles.Where(f => f.HasShelvedVersion).ToList();
            if (conflictingFiles.Count > 0)
            {
                HasConflicts = true;
                ConflictMessage = $"{conflictingFiles.Count} file(s) have existing shelved versions that will be replaced.";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load files for review creation");
            await _notificationService.NotifyError("Failed to load changelist files");
        }
        finally
        {
            IsLoadingFiles = false;
        }
    }

    private List<UserRecord> _allUsers = new();

    private async Task LoadUsersAsync()
    {
        IsLoadingUsers = true;
        try
        {
            _allUsers = (await _perforceService.UsersAsync()).ToList();
            FilterAvailableUsers();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load users for reviewer selection");
        }
        finally
        {
            IsLoadingUsers = false;
        }
    }

    private void FilterAvailableUsers()
    {
        AvailableUsers.Clear();

        var existingReviewers = Reviewers.Select(r => r.User).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var filtered = _allUsers
            .Where(u => !existingReviewers.Contains(u.User))
            .Where(u => string.IsNullOrEmpty(ReviewerSearchText) ||
                        u.User.Contains(ReviewerSearchText, StringComparison.OrdinalIgnoreCase) ||
                        (u.FullName?.Contains(ReviewerSearchText, StringComparison.OrdinalIgnoreCase) ?? false))
            .Take(20)
            .Select(u => u.User);

        foreach (var user in filtered)
        {
            AvailableUsers.Add(user);
        }
    }

    #region Commands

    [ReactiveCommand]
    private void GoToNextStep()
    {
        if (CurrentStep < 2)
        {
            CurrentStep++;
        }
    }

    [ReactiveCommand]
    private void GoToPreviousStep()
    {
        if (CurrentStep > 1)
        {
            CurrentStep--;
        }
    }

    [ReactiveCommand]
    private void AddReviewer()
    {
        if (!string.IsNullOrWhiteSpace(SelectedUserToAdd))
        {
            var user = _allUsers.FirstOrDefault(u => 
                string.Equals(u.User, SelectedUserToAdd, StringComparison.OrdinalIgnoreCase));
            
            Reviewers.Add(new ReviewerItem(
                SelectedUserToAdd,
                user?.FullName ?? SelectedUserToAdd,
                isRequired: false));

            SelectedUserToAdd = null;
            ReviewerSearchText = string.Empty;
            FilterAvailableUsers();
        }
    }

    [ReactiveCommand]
    private void AddReviewerFromText()
    {
        if (!string.IsNullOrWhiteSpace(ReviewerSearchText))
        {
            var existingReviewers = Reviewers.Select(r => r.User).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!existingReviewers.Contains(ReviewerSearchText))
            {
                var user = _allUsers.FirstOrDefault(u => 
                    string.Equals(u.User, ReviewerSearchText, StringComparison.OrdinalIgnoreCase));
                
                Reviewers.Add(new ReviewerItem(
                    ReviewerSearchText,
                    user?.FullName ?? ReviewerSearchText,
                    isRequired: false));

                ReviewerSearchText = string.Empty;
                FilterAvailableUsers();
            }
        }
    }

    [ReactiveCommand]
    private void RemoveReviewer(ReviewerItem? reviewer)
    {
        if (reviewer != null)
        {
            Reviewers.Remove(reviewer);
            FilterAvailableUsers();
        }
    }

    [ReactiveCommand]
    private void ToggleReviewerRequired(ReviewerItem? reviewer)
    {
        if (reviewer != null)
        {
            reviewer.IsRequired = !reviewer.IsRequired;
        }
    }

    [ReactiveCommand]
    private void SelectAllOpenedFiles()
    {
        // Select all files (not just visible ones)
        foreach (var file in _allOpenedFiles)
        {
            file.IsSelected = true;
        }
    }

    [ReactiveCommand]
    private void DeselectAllOpenedFiles()
    {
        // Deselect all files (not just visible ones)
        foreach (var file in _allOpenedFiles)
        {
            file.IsSelected = false;
        }
    }

    [ReactiveCommand]
    private void GoToFirstPage()
    {
        CurrentPage = 1;
        RefreshOpenedFiles();
    }

    [ReactiveCommand]
    private void GoToPreviousPage()
    {
        if (CurrentPage > 1)
        {
            CurrentPage--;
            RefreshOpenedFiles();
        }
    }

    [ReactiveCommand]
    private void GoToNextPage()
    {
        if (CurrentPage < TotalPages)
        {
            CurrentPage++;
            RefreshOpenedFiles();
        }
    }

    [ReactiveCommand]
    private void GoToLastPage()
    {
        CurrentPage = TotalPages;
        RefreshOpenedFiles();
    }

    private void RefreshOpenedFiles()
    {
        List<ReviewFileItem> filteredOpened = [];
        foreach (ReviewFileItem file in _allOpenedFiles)
        {
            if (MatchesFilter(file))
            {
                filteredOpened.Add(file);
            }
        }

        TotalCount = filteredOpened.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling((double)Math.Max(TotalCount, 1) / PageSize));
        
        // Clamp current page
        if (CurrentPage > TotalPages) CurrentPage = TotalPages;
        if (CurrentPage < 1) CurrentPage = 1;

        // Paginate
        var pagedOpened = filteredOpened
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        OpenedFiles.Clear();
        foreach (var file in pagedOpened)
        {
            OpenedFiles.Add(file);
        }

        // Update has flags based on all files, not filtered
        HasOpenedFiles = _allOpenedFiles.Count > 0;
        ResultTotals = $"{OpenedFiles.Count} / {TotalCount}";
    }

    private bool MatchesFilter(ReviewFileItem file)
    {
        if (!string.IsNullOrWhiteSpace(TextFilter) &&
            !file.DepotFile.Contains(TextFilter, StringComparison.OrdinalIgnoreCase) &&
            !file.Action.Contains(TextFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(ActionFilter) &&
            !ActionFilter.Equals(ActionType.All.ToString(), StringComparison.OrdinalIgnoreCase) &&
            !file.Action.Contains(ActionFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(TypeFilter) &&
            !TypeFilter.Equals(AllTypesOption, StringComparison.OrdinalIgnoreCase) &&
            !file.FileType.Equals(TypeFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private void RefreshTypeOptions()
    {
        List<string> types = _allOpenedFiles
            .Select(file => file.FileType)
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(type => type, StringComparer.OrdinalIgnoreCase)
            .ToList();

        TypeOptions.Clear();
        TypeOptions.Add(AllTypesOption);
        foreach (string type in types)
        {
            TypeOptions.Add(type);
        }

        if (!TypeOptions.Contains(TypeFilter, StringComparer.OrdinalIgnoreCase))
        {
            TypeFilter = AllTypesOption;
        }
    }

    private static bool SupportsPromotedShelves(InfoRecord? info)
    {
        string serverServices = info?.ServerServices?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(serverServices))
        {
            return false;
        }

        return !string.Equals(serverServices, "standard", StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    protected override async Task<bool> ValidateAsync()
    {
        if (CurrentStep == 1)
        {
            // Validate step 1 - must have at least one file selected (check all files, not just visible page)
            var selectedOpenedFiles = _allOpenedFiles.Where(f => f.IsSelected).ToList();
            if (selectedOpenedFiles.Count == 0 && _shelvedFilesCount == 0)
            {
                await _notificationService.NotifyWarning("Please select at least one file for the review.");
                return false;
            }
            return true;
        }

        // Validate step 2
        if (string.IsNullOrWhiteSpace(ReviewDescription))
        {
            await _notificationService.NotifyWarning("Review description is required.");
            return false;
        }

        return true;
    }

    protected override async Task<bool> OnOKAsync()
    {
        // If on step 1, go to step 2 instead of closing
        if (CurrentStep == 1)
        {
            if (await ValidateAsync())
            {
                GoToNextStep();
            }
            return false; // Don't close dialog
        }

        // On step 2, create the review
        if (!await ValidateAsync())
        {
            return false;
        }

        IsCreatingReview = true;
        try
        {
            // First, shelve the selected files if needed
            // Use _allOpenedFiles to get all selected files, not just the visible page
            var selectedOpenedFiles = _allOpenedFiles.Where(f => f.IsSelected).Select(f => f.DepotFile).ToList();
            if (selectedOpenedFiles.Count > 0)
            {
                ShelveFilesOutcome shelveOutcome = await _perforceService.ShelveDetailedAsync(
                    ChangeId,
                    selectedOpenedFiles,
                    promoteShelf: MakeShelfGloballyAccessible,
                    leaveUnchanged: DontShelveUnchanged);

                if (shelveOutcome.HasErrors)
                {
                    PerforceIssue? swarmIssue = shelveOutcome.Issues.FirstOrDefault(issue => IsServerSideSwarmShelveValidationFailure(issue.Message))
                        ?? (HasServerSideSwarmShelveValidationFailure(shelveOutcome.Issues) ? shelveOutcome.Issues.FirstOrDefault() : null);
                    if (swarmIssue != null)
                    {
                        _logger.Error("Perforce server-side Swarm validation failed while shelving files for review: {Message}", swarmIssue.Message);
                        await _notificationService.NotifyError(
                            "Perforce server-side Swarm validation failed during shelve. The server could not contact or validate against Swarm. Check the Swarm trigger/container configuration and try again.",
                            "Swarm Validation Failed");
                        return false;
                    }

                    string message = shelveOutcome.Issues.FirstOrDefault(issue => issue.Severity == PerforceIssueSeverity.Error)?.Message
                        ?? "Failed to shelve files for review.";
                    await _notificationService.NotifyError(message, "Shelve Failed");
                    return false;
                }

                if (shelveOutcome.ShelvedFiles.Count == 0)
                {
                    await _notificationService.NotifyError("Failed to shelve files for review.");
                    return false;
                }

                // Handle post-shelve options
                if (RevertAfterShelve)
                {
                    await _perforceService.RevertAsync(selectedOpenedFiles);
                }
            }

            // Create the review
            var reviewerUsernames = Reviewers.Select(r => r.User).ToList();
            var review = await _swarmService.CreateReviewAsync(
                ChangeId,
                ReviewDescription,
                reviewerUsernames);

            if (review == null)
            {
                await _notificationService.NotifyError("Failed to create Swarm review.");
                return false;
            }

            // Add required reviewers separately if any
            var requiredReviewers = Reviewers.Where(r => r.IsRequired).Select(r => r.User).ToList();
            if (requiredReviewers.Count > 0)
            {
                await _swarmService.AddReviewersAsync(review.Id, requiredReviewers, required: true);
            }

            await _notificationService.NotifySuccess($"Review #{review.Id} created successfully!");

            // Open in Code Review tool if requested
            if (OpenAssociatedReview)
            {
                await _toolNavigationService.OpenReviewAsync(review.Id);
            }

            DialogResult = true;
            RequestClose?.Invoke(this, true);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to create Swarm review");
            await _notificationService.NotifyError($"Failed to create review: {ex.Message}");
            return false;
        }
        finally
        {
            IsCreatingReview = false;
        }
    }

    private static bool IsServerSideSwarmShelveValidationFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        bool hasShelveValidationFailed = message.Contains("shelve validation failed", StringComparison.OrdinalIgnoreCase);
        bool hasSwarmValidationFailed = message.Contains("swarm", StringComparison.OrdinalIgnoreCase)
            && message.Contains("validation failed", StringComparison.OrdinalIgnoreCase);
        return hasShelveValidationFailed && hasSwarmValidationFailed;
    }

    private static bool HasServerSideSwarmShelveValidationFailure(IEnumerable<PerforceIssue> issues)
    {
        bool hasShelveValidationFailed = false;
        bool hasSwarmValidationFailed = false;

        foreach (PerforceIssue issue in issues)
        {
            if (string.IsNullOrWhiteSpace(issue.Message))
            {
                continue;
            }

            if (issue.Message.Contains("shelve validation failed", StringComparison.OrdinalIgnoreCase))
            {
                hasShelveValidationFailed = true;
            }

            if (issue.Message.Contains("swarm", StringComparison.OrdinalIgnoreCase)
                && issue.Message.Contains("validation failed", StringComparison.OrdinalIgnoreCase))
            {
                hasSwarmValidationFailed = true;
            }
        }

        return hasShelveValidationFailed && hasSwarmValidationFailed;
    }

    // Expose RequestClose for the OnOKAsync override
    public new event EventHandler<object?>? RequestClose;
}

/// <summary>
/// Result data returned from the CreateReviewDialog.
/// </summary>
public class CreateReviewDialogResult
{
    public bool IsConfirmed { get; set; }
    public int ReviewId { get; set; }
}
