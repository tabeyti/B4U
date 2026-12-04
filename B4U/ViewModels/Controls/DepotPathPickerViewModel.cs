using System;
using System.Collections.Generic;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Controls;

/// <summary>
/// Reusable autocomplete state for choosing a Perforce depot path.
/// </summary>
public partial class DepotPathPickerViewModel : ViewModelBase
{
    private readonly IDepotPathSuggestionService _suggestionService;
    private readonly ILogger _logger;
    private int _suggestionVersion;
    private string? _explicitSuggestionPath;

    /// <summary>
    /// Gets or sets the entered depot path.
    /// </summary>
    [Reactive] private string _path = string.Empty;

    /// <summary>
    /// Gets the current autocomplete candidates.
    /// </summary>
    [Reactive] private IReadOnlyList<string> _suggestions = Array.Empty<string>();

    /// <summary>
    /// Gets or sets whether the autocomplete popup is open.
    /// </summary>
    [Reactive] private bool _isSuggestionPopupOpen;

    /// <summary>
    /// Gets whether inline text completion is enabled.
    /// </summary>
    [Reactive] private bool _isTextCompletionEnabled = true;

    /// <summary>
    /// Gets or sets whether the path is supplied by a branch mapping and cannot be edited.
    /// </summary>
    [Reactive] private bool _isReadOnly;

    /// <summary>
    /// Initializes a new depot path picker.
    /// </summary>
    public DepotPathPickerViewModel(
        IDepotPathSuggestionService suggestionService,
        ILogger logger)
    {
        _suggestionService = suggestionService;
        _logger = logger;

        this.WhenAnyValue(viewModel => viewModel.Path)
            .ThrottleOnScheduler(TimeSpan.FromMilliseconds(150), RxSchedulers.MainThreadScheduler)
            .DistinctUntilChanged()
            .Subscribe(path => _ = UpdateSuggestionsAsync(path));

        this.WhenAnyValue(viewModel => viewModel.IsSuggestionPopupOpen)
            .Skip(1)
            .Where(isOpen => !isOpen)
            .Subscribe(_ => EndExplicitSuggestionMode());
    }

    /// <summary>
    /// Loads every path at the current depot location and opens the popup.
    /// </summary>
    [ReactiveCommand]
    private async Task ShowAllSuggestions()
    {
        if (IsReadOnly)
        {
            return;
        }

        string path = Path;
        _explicitSuggestionPath = path;
        IsTextCompletionEnabled = false;
        int version = Interlocked.Increment(ref _suggestionVersion);
        try
        {
            IReadOnlyList<string> suggestions = await _suggestionService.GetChildrenAsync(path);
            if (version != Volatile.Read(ref _suggestionVersion))
            {
                return;
            }

            Suggestions = suggestions;
            IsSuggestionPopupOpen = suggestions.Count > 0;
            if (suggestions.Count == 0)
            {
                EndExplicitSuggestionMode();
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not show depot path suggestions for {Path}", path);
            if (version == Volatile.Read(ref _suggestionVersion))
            {
                Suggestions = Array.Empty<string>();
                IsSuggestionPopupOpen = false;
            }
        }
    }

    private async Task UpdateSuggestionsAsync(string path)
    {
        if (IsReadOnly || string.Equals(path, _explicitSuggestionPath, StringComparison.Ordinal))
        {
            return;
        }

        _explicitSuggestionPath = null;
        IsTextCompletionEnabled = true;
        int version = Interlocked.Increment(ref _suggestionVersion);
        try
        {
            IReadOnlyList<string> suggestions = await _suggestionService.GetSuggestionsAsync(path);
            if (version == Volatile.Read(ref _suggestionVersion))
            {
                Suggestions = suggestions;
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not update depot path suggestions for {Path}", path);
            if (version == Volatile.Read(ref _suggestionVersion))
            {
                Suggestions = Array.Empty<string>();
            }
        }
    }

    private void EndExplicitSuggestionMode()
    {
        _explicitSuggestionPath = null;
        IsTextCompletionEnabled = true;
    }
}
