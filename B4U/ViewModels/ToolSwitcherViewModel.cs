using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reactive;
using System.Threading.Tasks;
using Dock.Model.Controls;
using Dock.Model.Core;
using B4U.Services.Base;
using B4U.Services;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

/// <summary>
/// ViewModel for the tool switcher overlay (Ctrl+Tab functionality).
/// Tracks tool activation history and provides quick switching between tools.
/// </summary>
public partial class ToolSwitcherViewModel : ViewModelBase
{
    private readonly ToolNavigationHistory _navigationHistory = new();
    private readonly ILayoutService _layoutService;
    private readonly DockFactory _dockFactory;
    private readonly List<IDock> _observedDocks = new();
    private bool _suppressHistoryRecording;
    
    /// <summary>
    /// Tools displayed in the switcher, ordered by most recently used.
    /// </summary>
    public ObservableCollection<ToolViewModelBase> Tools { get; } = new();

    /// <summary>
    /// Layouts displayed in the switcher.
    /// </summary>
    public ObservableCollection<SwitcherLayoutItemViewModel> Layouts { get; } = new();
    
    /// <summary>
    /// Currently selected tool in the switcher.
    /// </summary>
    [Reactive] private ToolViewModelBase? _selectedTool;
    
    /// <summary>
    /// Whether the switcher overlay is currently visible.
    /// </summary>
    [Reactive] private bool _isOpen;
    
    /// <summary>
    /// Index of the currently selected tool.
    /// </summary>
    [Reactive] private int _selectedIndex;

    /// <summary>
    /// Index of the currently selected layout.
    /// </summary>
    [Reactive] private int _selectedLayoutIndex;

    /// <summary>
    /// Currently selected layout in the switcher.
    /// </summary>
    [Reactive] private SwitcherLayoutItemViewModel? _selectedLayout;

    /// <summary>
    /// Whether the tools pane is currently focused.
    /// </summary>
    [Reactive] private bool _isToolsPaneFocused = true;

    /// <summary>
    /// Command to confirm selection and switch to the selected tool.
    /// </summary>
    public ReactiveCommand<Unit, Unit> ConfirmSelectionCommand { get; }
    
    /// <summary>
    /// Command to cancel and close the switcher.
    /// </summary>
    public ReactiveCommand<Unit, Unit> CancelCommand { get; }

    public ToolSwitcherViewModel(ILayoutService layoutService, DockFactory dockFactory)
    {
        _layoutService = layoutService;
        _dockFactory = dockFactory;

        ConfirmSelectionCommand = ReactiveCommand.Create(ConfirmSelection);
        CancelCommand = ReactiveCommand.Create(Cancel);
        
        // Sync SelectedTool with SelectedIndex
        this.WhenAnyValue(x => x.SelectedIndex)
            .Subscribe(index =>
            {
                if (index >= 0 && index < Tools.Count)
                {
                    SelectedTool = Tools[index];
                }
            });

        // Sync SelectedLayout with SelectedLayoutIndex
        this.WhenAnyValue(x => x.SelectedLayoutIndex)
            .Subscribe(index =>
            {
                if (index >= 0 && index < Layouts.Count)
                {
                    SelectedLayout = Layouts[index];
                }
            });

        _layoutService.LayoutsChanged += (_, _) => RefreshLayouts();
        _layoutService.ActiveLayoutChanged += (_, _) => RefreshLayouts();
    }

    /// <summary>
    /// Initializes the tool list. Called once after all tools are registered.
    /// </summary>
    public void Initialize(IReadOnlyList<ToolViewModelBase> tools)
    {
        _navigationHistory.RegisterTools(tools);
    }

    /// <summary>
    /// Records that a tool was activated, updating the history.
    /// </summary>
    public void RecordToolActivation(ToolViewModelBase tool)
    {
        if (_suppressHistoryRecording)
        {
            return;
        }

        _navigationHistory.RecordActivation(tool);
    }

    /// <summary>
    /// Attaches to the current dock layout so focus changes update navigation history.
    /// </summary>
    public void AttachLayout(IRootDock? rootDock)
    {
        DetachObservedDocks();

        if (rootDock == null)
        {
            return;
        }

        ObserveDockRecursive(rootDock);

        if (TryGetCurrentTool(rootDock, out ToolViewModelBase? activeTool) && activeTool != null)
        {
            RecordToolActivation(activeTool);
        }
    }

    /// <summary>
    /// Opens the switcher overlay, selecting the previously active tool.
    /// </summary>
    public void Open()
    {
        IReadOnlyList<ToolViewModelBase> switcherTools = _navigationHistory.BuildSwitcherToolList();
        if (switcherTools.Count == 0)
        {
            return;
        }

        Tools.Clear();
        foreach (ToolViewModelBase tool in switcherTools)
        {
            Tools.Add(tool);
        }

        RefreshLayouts();
        
        // Select the second item (previous tool) if available, otherwise first
        SelectedIndex = Tools.Count > 1 ? 1 : 0;
        IsToolsPaneFocused = true;
        IsOpen = true;
    }

    /// <summary>
    /// Moves selection to the next tool in the list.
    /// </summary>
    public void SelectNext()
    {
        if (IsToolsPaneFocused)
        {
            if (Tools.Count == 0)
                return;

            SelectedIndex = (SelectedIndex + 1) % Tools.Count;
            return;
        }

        if (Layouts.Count == 0)
            return;

        SelectedLayoutIndex = (SelectedLayoutIndex + 1) % Layouts.Count;
    }

    /// <summary>
    /// Moves selection to the previous tool in the list.
    /// </summary>
    public void SelectPrevious()
    {
        if (IsToolsPaneFocused)
        {
            if (Tools.Count == 0)
                return;

            SelectedIndex = (SelectedIndex - 1 + Tools.Count) % Tools.Count;
            return;
        }

        if (Layouts.Count == 0)
            return;

        SelectedLayoutIndex = (SelectedLayoutIndex - 1 + Layouts.Count) % Layouts.Count;
    }

    /// <summary>
    /// Moves focus to the tools pane.
    /// </summary>
    public void FocusToolsPane()
    {
        IsToolsPaneFocused = true;
    }

    /// <summary>
    /// Moves focus to the layouts pane.
    /// </summary>
    public void FocusLayoutsPane()
    {
        IsToolsPaneFocused = false;
    }

    /// <summary>
    /// Confirms the selection and activates the selected tool.
    /// </summary>
    private void ConfirmSelection()
    {
        if (IsToolsPaneFocused)
        {
            if (SelectedTool != null)
            {
                ActivateTool(SelectedTool, addToHistory: true);
            }
        }
        else
        {
            if (SelectedLayout != null)
            {
                _ = SwitchToLayoutAsync(SelectedLayout.LayoutId);
            }
        }

        IsOpen = false;
    }

    /// <summary>
    /// Cancels the switcher without changing the active tool.
    /// </summary>
    private void Cancel()
    {
        IsOpen = false;
    }

    /// <summary>
    /// Gets the currently active tool.
    /// </summary>
    public ToolViewModelBase? CurrentTool => _navigationHistory.CurrentTool;
    
    /// <summary>
    /// Gets the previously active tool (second in history).
    /// </summary>
    public ToolViewModelBase? PreviousTool => _navigationHistory.PreviousTool;

    /// <summary>
    /// Quick-switches to the previous tool without showing the overlay.
    /// Used when Ctrl+Tab is pressed and released quickly.
    /// </summary>
    public void QuickSwitch()
    {
        if (PreviousTool != null)
        {
            ActivateTool(PreviousTool, addToHistory: true);
        }
    }

    /// <summary>
    /// Navigates backward through focused tool history.
    /// </summary>
    public void NavigateBackward()
    {
        if (_navigationHistory.TryMoveBackward(out ToolViewModelBase? tool) && tool != null)
        {
            ActivateTool(tool, addToHistory: false);
        }
    }

    /// <summary>
    /// Navigates forward through focused tool history.
    /// </summary>
    public void NavigateForward()
    {
        if (_navigationHistory.TryMoveForward(out ToolViewModelBase? tool) && tool != null)
        {
            ActivateTool(tool, addToHistory: false);
        }
    }

    private void RefreshLayouts()
    {
        string activeLayoutId = _layoutService.ActiveLayout.Id;

        Layouts.Clear();
        foreach (var layout in _layoutService.Layouts)
        {
            Layouts.Add(new SwitcherLayoutItemViewModel(
                layout.Id,
                layout.Name,
                layout.IconKey,
                layout.IconColor,
                layout.Id == activeLayoutId));
        }

        if (Layouts.Count == 0)
        {
            SelectedLayoutIndex = -1;
            SelectedLayout = null;
            return;
        }

        int activeIndex = -1;
        for (int i = 0; i < Layouts.Count; i++)
        {
            if (Layouts[i].IsActive)
            {
                activeIndex = i;
                break;
            }
        }

        SelectedLayoutIndex = activeIndex >= 0 ? activeIndex : 0;
    }

    private async Task SwitchToLayoutAsync(string layoutId)
    {
        await _layoutService.SwitchToLayoutAsync(layoutId);
    }

    private void ActivateTool(ToolViewModelBase tool, bool addToHistory)
    {
        _suppressHistoryRecording = !addToHistory;
        try
        {
            _dockFactory.ShowTool(tool);

            if (addToHistory)
            {
                RecordToolActivation(tool);
            }
        }
        finally
        {
            _suppressHistoryRecording = false;
        }
    }

    private void ObserveDockRecursive(IDock dock)
    {
        if (_observedDocks.Contains(dock))
        {
            return;
        }

        _observedDocks.Add(dock);
        if (dock is INotifyPropertyChanged notifyPropertyChanged)
        {
            notifyPropertyChanged.PropertyChanged += OnDockPropertyChanged;
        }

        if (dock.VisibleDockables is { } visibleDockables)
        {
            foreach (IDockable dockable in visibleDockables)
            {
                if (dockable is IDock childDock)
                {
                    ObserveDockRecursive(childDock);
                }
            }
        }

        if (dock is IRootDock rootDock && rootDock.Windows is { } windows)
        {
            foreach (IDockWindow window in windows)
            {
                if (window.Layout is { } windowLayout)
                {
                    ObserveDockRecursive(windowLayout);
                }
            }
        }
    }

    private void DetachObservedDocks()
    {
        foreach (IDock dock in _observedDocks)
        {
            if (dock is INotifyPropertyChanged notifyPropertyChanged)
            {
                notifyPropertyChanged.PropertyChanged -= OnDockPropertyChanged;
            }
        }

        _observedDocks.Clear();
    }

    private void OnDockPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressHistoryRecording
            || sender is not IDock dock
            || (e.PropertyName != nameof(IDock.ActiveDockable) && e.PropertyName != nameof(IDock.FocusedDockable)))
        {
            return;
        }

        if (dock.FocusedDockable is ToolViewModelBase focusedTool)
        {
            RecordToolActivation(focusedTool);
            return;
        }

        if (dock.ActiveDockable is ToolViewModelBase activeTool)
        {
            RecordToolActivation(activeTool);
        }
    }

    private static bool TryGetCurrentTool(IDock dock, out ToolViewModelBase? tool)
    {
        if (dock.FocusedDockable is ToolViewModelBase focusedTool)
        {
            tool = focusedTool;
            return true;
        }

        if (dock.ActiveDockable is ToolViewModelBase activeTool)
        {
            tool = activeTool;
            return true;
        }

        if (dock.VisibleDockables is { } visibleDockables)
        {
            foreach (IDockable dockable in visibleDockables)
            {
                if (dockable is IDock childDock && TryGetCurrentTool(childDock, out tool))
                {
                    return true;
                }
            }
        }

        if (dock is IRootDock rootDock && rootDock.Windows is { } windows)
        {
            foreach (IDockWindow window in windows)
            {
                if (window.Layout is { } windowLayout && TryGetCurrentTool(windowLayout, out tool))
                {
                    return true;
                }
            }
        }

        tool = null;
        return false;
    }
}

internal sealed class ToolNavigationHistory
{
    private readonly List<ToolViewModelBase> _knownTools = new();
    private readonly List<ToolViewModelBase> _entries = new();
    private int _currentIndex = -1;

    public ToolViewModelBase? CurrentTool =>
        _currentIndex >= 0 && _currentIndex < _entries.Count ? _entries[_currentIndex] : null;

    public ToolViewModelBase? PreviousTool =>
        _currentIndex > 0 && _currentIndex - 1 < _entries.Count ? _entries[_currentIndex - 1] : null;

    public void RegisterTools(IReadOnlyList<ToolViewModelBase> tools)
    {
        foreach (ToolViewModelBase tool in tools)
        {
            RegisterTool(tool);
        }
    }

    public void RecordActivation(ToolViewModelBase tool)
    {
        RegisterTool(tool);

        if (ReferenceEquals(CurrentTool, tool))
        {
            return;
        }

        if (_currentIndex >= 0 && _currentIndex < _entries.Count - 1)
        {
            _entries.RemoveRange(_currentIndex + 1, _entries.Count - _currentIndex - 1);
        }

        _entries.Add(tool);
        _currentIndex = _entries.Count - 1;
    }

    public bool TryMoveBackward(out ToolViewModelBase? tool)
    {
        if (_entries.Count == 0)
        {
            tool = null;
            return false;
        }

        if (_currentIndex > 0)
        {
            _currentIndex--;
        }
        else if (_entries.Count > 1)
        {
            _currentIndex = _entries.Count - 1;
        }

        tool = CurrentTool;
        return tool != null;
    }

    public bool TryMoveForward(out ToolViewModelBase? tool)
    {
        if (_entries.Count == 0)
        {
            tool = null;
            return false;
        }

        if (_currentIndex < _entries.Count - 1)
        {
            _currentIndex++;
        }
        else if (_entries.Count > 1)
        {
            _currentIndex = 0;
        }

        tool = CurrentTool;
        return tool != null;
    }

    public IReadOnlyList<ToolViewModelBase> BuildSwitcherToolList()
    {
        if (_entries.Count == 0)
        {
            return Array.Empty<ToolViewModelBase>();
        }

        List<ToolViewModelBase> orderedTools = new();
        HashSet<ToolViewModelBase> seenTools = new();

        for (int i = _currentIndex; i >= 0; i--)
        {
            ToolViewModelBase tool = _entries[i];
            if (seenTools.Add(tool))
            {
                orderedTools.Add(tool);
            }
        }

        for (int i = _currentIndex + 1; i < _entries.Count; i++)
        {
            ToolViewModelBase tool = _entries[i];
            if (seenTools.Add(tool))
            {
                orderedTools.Add(tool);
            }
        }

        for (int i = _knownTools.Count - 1; i >= 0; i--)
        {
            ToolViewModelBase tool = _knownTools[i];
            if (seenTools.Add(tool))
            {
                orderedTools.Add(tool);
            }
        }

        return orderedTools;
    }

    private void RegisterTool(ToolViewModelBase tool)
    {
        if (!_knownTools.Contains(tool))
        {
            _knownTools.Add(tool);
        }
    }
}

public sealed class SwitcherLayoutItemViewModel
{
    public string LayoutId { get; }
    public string Name { get; }
    public string IconKey { get; }
    public string IconColor { get; }
    public bool IsActive { get; }

    public SwitcherLayoutItemViewModel(string layoutId, string name, string iconKey, string iconColor, bool isActive)
    {
        LayoutId = layoutId;
        Name = name;
        IconKey = iconKey;
        IconColor = iconColor;
        IsActive = isActive;
    }
}
