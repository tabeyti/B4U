using System;
using System.Collections.ObjectModel;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

/// <summary>
/// ViewModel for the searchable tool palette opened with Ctrl+P.
/// </summary>
public partial class ToolPaletteViewModel : ViewModelBase
{
    private readonly IToolPaletteService _toolPaletteService;

    /// <summary>
    /// Tools currently matching <see cref="SearchText"/>.
    /// </summary>
    public ObservableCollection<ToolViewModelBase> FilteredTools { get; } = new();

    /// <summary>
    /// Whether the palette overlay is visible.
    /// </summary>
    [Reactive] private bool _isOpen;

    /// <summary>
    /// Current search text.
    /// </summary>
    [Reactive] private string _searchText = string.Empty;

    /// <summary>
    /// Selected filtered tool index.
    /// </summary>
    [Reactive] private int _selectedIndex = -1;

    /// <summary>
    /// Selected filtered tool.
    /// </summary>
    [Reactive] private ToolViewModelBase? _selectedTool;

    /// <summary>
    /// Whether the current filter has no tool matches.
    /// </summary>
    [Reactive] private bool _hasNoMatches;

    /// <summary>
    /// Raised after a palette selection activates a tool so the view can restore keyboard focus.
    /// </summary>
    public event Action<ToolViewModelBase>? ToolActivated;

    /// <summary>
    /// Creates a new tool palette.
    /// </summary>
    public ToolPaletteViewModel(IToolPaletteService toolPaletteService)
    {
        _toolPaletteService = toolPaletteService;

        this.WhenAnyValue(x => x.SearchText)
            .Subscribe(_ => RefreshFilter());

        this.WhenAnyValue(x => x.SelectedIndex)
            .Subscribe(index =>
            {
                SelectedTool = index >= 0 && index < FilteredTools.Count
                    ? FilteredTools[index]
                    : null;
            });
    }

    /// <summary>
    /// Opens the palette and resets the filter.
    /// </summary>
    public void Open()
    {
        SearchText = string.Empty;
        RefreshFilter();
        IsOpen = FilteredTools.Count > 0;
    }

    /// <summary>
    /// Selects the next matching tool.
    /// </summary>
    public void SelectNext()
    {
        if (FilteredTools.Count == 0)
        {
            return;
        }

        SelectedIndex = (SelectedIndex + 1) % FilteredTools.Count;
    }

    /// <summary>
    /// Selects the previous matching tool.
    /// </summary>
    public void SelectPrevious()
    {
        if (FilteredTools.Count == 0)
        {
            return;
        }

        SelectedIndex = (SelectedIndex - 1 + FilteredTools.Count) % FilteredTools.Count;
    }

    /// <summary>
    /// Confirms the current selection and activates the selected tool.
    /// </summary>
    [ReactiveCommand]
    private void ConfirmSelection()
    {
        if (SelectedTool == null)
        {
            return;
        }

        ToolViewModelBase activatedTool = SelectedTool;
        _toolPaletteService.ActivateTool(activatedTool);
        IsOpen = false;
        ToolActivated?.Invoke(activatedTool);
    }

    /// <summary>
    /// Closes the palette without activating a tool.
    /// </summary>
    [ReactiveCommand]
    private void Cancel()
    {
        IsOpen = false;
    }

    private void RefreshFilter()
    {
        ToolViewModelBase? previousSelection = SelectedTool;
        string query = SearchText.Trim();

        FilteredTools.Clear();
        foreach (ToolViewModelBase tool in _toolPaletteService.Tools)
        {
            if (IsMatch(tool, query))
            {
                FilteredTools.Add(tool);
            }
        }

        HasNoMatches = FilteredTools.Count == 0;
        SelectedIndex = ChooseSelectedIndex(previousSelection);
        SelectedTool = SelectedIndex >= 0 && SelectedIndex < FilteredTools.Count
            ? FilteredTools[SelectedIndex]
            : null;
    }

    private int ChooseSelectedIndex(ToolViewModelBase? previousSelection)
    {
        if (FilteredTools.Count == 0)
        {
            return -1;
        }

        if (previousSelection != null)
        {
            for (int i = 0; i < FilteredTools.Count; i++)
            {
                if (ReferenceEquals(FilteredTools[i], previousSelection))
                {
                    return i;
                }
            }
        }

        return 0;
    }

    private static bool IsMatch(ToolViewModelBase tool, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return ContainsIgnoreCase(tool.Title, query)
            || ContainsIgnoreCase(tool.Id, query);
    }

    private static bool ContainsIgnoreCase(string? value, string query) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains(query, StringComparison.OrdinalIgnoreCase);
}
