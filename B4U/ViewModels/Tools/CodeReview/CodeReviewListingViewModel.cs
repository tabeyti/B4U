using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Dock.Model.ReactiveUI.Controls;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Models.CodeReview;
using B4U.Services.Base;

namespace B4U.ViewModels.Tools.CodeReview;

/// <summary>
/// Discovery/listing view for code reviews. Shown when no review document is active.
/// Provides preset quick-filters (My Reviews, Needs My Review, Recent) plus advanced
/// filters for user, status, and date range.
/// </summary>
public partial class CodeReviewListingViewModel : Document
{
    private readonly ILogger _logger;
    private readonly ICodeReviewService _codeReviewService;
    private readonly IUserCacheService _userCacheService;
    private readonly IToolNavigationService _toolNavigationService;

    [Reactive] private bool _isLoading;
    [Reactive] private CodeReviewListFilter _activeFilter = CodeReviewListFilter.MyReviews;
    [Reactive] private CodeReviewSummary? _selectedReview;
    [Reactive] private string? _errorMessage;
    [Reactive] private string _goToReviewId = string.Empty;

    // Advanced filter state
    [Reactive] private bool _isAdvancedFilterActive;
    [Reactive] private string _filterUserText = string.Empty;
    [Reactive] private string? _selectedFilterUser;
    [Reactive] private int _selectedStatusIndex;

    /// <summary>
    /// User suggestions for the autocomplete box (populated from IUserCacheService).
    /// </summary>
    public ObservableCollection<string> UserSuggestions { get; } = new();

    /// <summary>
    /// Status filter options. Index 0 = "Open" (default), 1 = "Closed", 2 = "All".
    /// </summary>
    public IReadOnlyList<string> StatusOptions { get; } = ["Open", "Closed", "All"];

    public ObservableCollection<CodeReviewSummary> Reviews { get; } = new();

    private Action<int>? _openReviewAction;

    public CodeReviewListingViewModel(
        ILogger logger,
        ICodeReviewService codeReviewService,
        IUserCacheService userCacheService,
        IToolNavigationService toolNavigationService)
    {
        _logger = logger;
        _codeReviewService = codeReviewService;
        _userCacheService = userCacheService;
        _toolNavigationService = toolNavigationService;

        Id = "CodeReviewListing";
        Title = "Reviews";
        CanClose = false;
        CanFloat = false;
        CanPin = false;

        this.WhenAnyValue(vm => vm.ActiveFilter)
            .Where(_ => !IsAdvancedFilterActive)
            .Throttle(TimeSpan.FromMilliseconds(100))
            .Subscribe(_ => Avalonia.Threading.Dispatcher.UIThread.Post(async () => await LoadReviewsAsync()));

        this.WhenAnyValue(vm => vm.SelectedReview)
            .Where(r => r != null)
            .Subscribe(review => _openReviewAction?.Invoke(review!.ReviewId));
    }

    public void SetOpenReviewAction(Action<int> action)
    {
        _openReviewAction = action;
    }

    [ReactiveCommand]
    private async Task NavigateToUserAsync(string? userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return;
        }

        await _toolNavigationService.ShowUserInUsersAsync(userName);
    }

    [ReactiveCommand]
    private void SetFilterMyReviews()
    {
        IsAdvancedFilterActive = false;
        ActiveFilter = CodeReviewListFilter.MyReviews;
        // Trigger reload since WhenAnyValue may not fire if value unchanged
        _ = LoadReviewsAsync();
    }

    [ReactiveCommand]
    private void SetFilterNeedsMyReview()
    {
        IsAdvancedFilterActive = false;
        ActiveFilter = CodeReviewListFilter.NeedsMyReview;
        _ = LoadReviewsAsync();
    }

    [ReactiveCommand]
    private void SetFilterRecent()
    {
        IsAdvancedFilterActive = false;
        ActiveFilter = CodeReviewListFilter.Recent;
        _ = LoadReviewsAsync();
    }

    [ReactiveCommand]
    private async Task SearchAsync()
    {
        IsAdvancedFilterActive = true;
        await LoadReviewsAsync();
    }

    [ReactiveCommand]
    private void ClearFilters()
    {
        FilterUserText = string.Empty;
        SelectedFilterUser = null;
        SelectedStatusIndex = 0;
        IsAdvancedFilterActive = false;
        ActiveFilter = CodeReviewListFilter.MyReviews;
        _ = LoadReviewsAsync();
    }

    [ReactiveCommand]
    private async Task RefreshAsync()
    {
        await LoadReviewsAsync();
    }

    [ReactiveCommand]
    private void GoToReview()
    {
        if (int.TryParse(GoToReviewId.Trim(), out int reviewId) && reviewId > 0)
        {
            _openReviewAction?.Invoke(reviewId);
            GoToReviewId = string.Empty;
        }
    }

    public async Task EnsureUserSuggestionsLoadedAsync()
    {
        if (UserSuggestions.Count > 0) return;

        await _userCacheService.EnsureLoadedAsync().ConfigureAwait(false);
        if (_userCacheService.UserNames.Count > 0)
        {
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                foreach (string user in _userCacheService.UserNames)
                {
                    UserSuggestions.Add(user);
                }
            });
        }
    }

    public async Task LoadReviewsAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        ErrorMessage = null;

        try
        {
            await EnsureUserSuggestionsLoadedAsync().ConfigureAwait(false);

            IReadOnlyList<CodeReviewSummary> results;

            if (IsAdvancedFilterActive)
            {
                CodeReviewListQuery query = BuildAdvancedQuery();
                results = await _codeReviewService.ListReviewsAsync(query).ConfigureAwait(false);
            }
            else
            {
                results = await _codeReviewService.ListReviewsAsync(ActiveFilter).ConfigureAwait(false);
            }

            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                Reviews.Clear();
                foreach (CodeReviewSummary summary in results)
                {
                    Reviews.Add(summary);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading review listing");
            ErrorMessage = "Failed to load reviews. Check Swarm connectivity.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private CodeReviewListQuery BuildAdvancedQuery()
    {
        // Determine user filter: use SelectedFilterUser (committed autocomplete) or raw text
        string? userFilter = !string.IsNullOrWhiteSpace(SelectedFilterUser)
            ? SelectedFilterUser
            : (!string.IsNullOrWhiteSpace(FilterUserText) ? FilterUserText.Trim() : null);

        // Map status index to Swarm state strings
        IReadOnlyList<string>? states = SelectedStatusIndex switch
        {
            0 => ["needsReview", "needsRevision", "approved:isPending"], // Open
            1 => ["approved:commit", "approved:notPending", "rejected", "archived"], // Closed
            _ => null // All
        };

        return new CodeReviewListQuery
        {
            Author = userFilter,
            States = states,
            Max = 50
        };
    }
}
