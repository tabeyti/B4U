using B4U.Configuration;
using B4U.Models;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace B4U.ViewModels;

/// <summary>
/// ViewModel for the layout sidebar that displays layout icons and handles
/// layout switching, creation, editing, and deletion.
/// </summary>
public partial class LayoutSidebarViewModel : ViewModelBase
{
    private readonly ILogger _logger;
    private readonly ILayoutService _layoutService;
    private readonly IDialogService _dialogService;
    private readonly INotificationService _notificationService;

    /// <summary>
    /// Collection of layout item view models for display in the sidebar.
    /// </summary>
    public ObservableCollection<LayoutItemViewModel> Layouts { get; } = new();

    /// <summary>
    /// The currently active layout item.
    /// </summary>
    [Reactive] private LayoutItemViewModel? _activeLayout;

    /// <summary>
    /// Whether the sidebar is in compact mode.
    /// </summary>
    [Reactive] private bool _isCompactMode = false;


    public LayoutSidebarViewModel(
        ILogger logger,
        ILayoutService layoutService,
        IDialogService dialogService,
        INotificationService notificationService,
        UserSettings userSettings)
    {
        _logger = logger;
        _layoutService = layoutService;
        _dialogService = dialogService;
        _notificationService = notificationService;

        // Subscribe to layout service events
        _layoutService.LayoutsChanged += OnLayoutsChanged;
        _layoutService.ActiveLayoutChanged += OnActiveLayoutChanged;

        userSettings.WhenAnyValue(us => us.IsCompactMode).Subscribe(isCompact =>
        {
            IsCompactMode = isCompact;
        });

        // Initial load
        RefreshLayouts();
    }

    private void RefreshLayouts()
    {
        Layouts.Clear();

        foreach (var layout in _layoutService.Layouts)
        {
            var item = new LayoutItemViewModel(layout);
            Layouts.Add(item);

            if (layout.Id == _layoutService.ActiveLayout.Id)
            {
                item.IsActive = true;
                ActiveLayout = item;
            }
        }

        _logger.Debug("Refreshed layouts sidebar with {Count} layouts", Layouts.Count);
    }

    private void OnLayoutsChanged(object? sender, EventArgs e)
    {
        RefreshLayouts();
    }

    private void OnActiveLayoutChanged(object? sender, LayoutDefinition layout)
    {
        foreach (var item in Layouts)
        {
            item.IsActive = item.Layout.Id == layout.Id;
            if (item.IsActive)
            {
                ActiveLayout = item;
            }
        }
    }

    [ReactiveCommand]
    private async Task CreateLayout()
    {
        var result = await _dialogService.ShowCreateLayoutDialogAsync(
            (name, excludeId) => _layoutService.ValidateLayoutName(name, excludeId));

        if (result?.IsConfirmed == true)
        {
            var layout = _layoutService.CreateLayout(
                result.LayoutName,
                result.Description,
                result.IconKey,
                result.IconColor,
                result.IsDefault);

            await _notificationService.NotifySuccess($"Layout '{layout.Name}' created.");
        }
    }

    [ReactiveCommand]
    private async Task SwitchLayout(LayoutItemViewModel? item)
    {
        if (item == null || item.Layout.Id == _layoutService.ActiveLayout.Id)
            return;

        bool success = await _layoutService.SwitchToLayoutAsync(item.Layout.Id);
        if (success)
        {
            _logger.Information("Switched to layout: {LayoutName}", item.Layout.Name);
        }
    }

    [ReactiveCommand]
    private async Task EditLayout(LayoutItemViewModel? item)
    {
        if (item == null)
            return;

        var result = await _dialogService.ShowEditLayoutDialogAsync(
            item.Layout,
            (name, excludeId) => _layoutService.ValidateLayoutName(name, excludeId));

        if (result?.IsConfirmed == true)
        {
            bool success = _layoutService.UpdateLayout(
                item.Layout.Id,
                result.LayoutName,
                result.Description,
                result.IconKey,
                result.IconColor,
                result.IsDefault);

            if (success)
            {
                await _notificationService.NotifySuccess($"Layout '{result.LayoutName}' updated.");
            }
        }
    }

    [ReactiveCommand]
    private async Task DeleteLayout(LayoutItemViewModel? item)
    {
        if (item == null)
            return;

        // Confirm deletion
        bool confirmed = await _dialogService.ShowConfirmationAsync(
            $"Are you sure you want to delete the layout '{item.Layout.Name}'?\n\nThis action cannot be undone.",
            "Delete Layout");

        if (confirmed)
        {
            bool success = _layoutService.DeleteLayout(item.Layout.Id);
            if (success)
            {
                await _notificationService.NotifySuccess($"Layout '{item.Layout.Name}' deleted.");
            }
        }
    }

    [ReactiveCommand]
    private void SaveLayout(LayoutItemViewModel? item)
    {
        if (item == null)
            return;

        _layoutService.SaveLayout(item.Layout);
        _ = _notificationService.NotifySuccess("Layout saved.");
    }

}

/// <summary>
/// View model for a single layout item in the sidebar.
/// </summary>
public partial class LayoutItemViewModel : ViewModelBase
{
    /// <summary>
    /// The underlying layout definition.
    /// </summary>
    public LayoutDefinition Layout { get; }

    /// <summary>
    /// Whether this layout is currently active.
    /// </summary>
    [Reactive] private bool _isActive;

    /// <summary>
    /// Display name for the layout.
    /// </summary>
    public string Name => Layout.Name;

    /// <summary>
    /// Icon key for the layout.
    /// </summary>
    public string IconKey => Layout.IconKey;

    /// <summary>
    /// Icon color in hex format.
    /// </summary>
    public string IconColor => Layout.IconColor;

    /// <summary>
    /// Whether this is the default layout.
    /// </summary>
    public bool IsDefault => Layout.IsDefault;

    /// <summary>
    /// Tooltip text for the layout button.
    /// </summary>
    public string ToolTip => Layout.IsDefault 
        ? $"{Layout.Name} (Default)" 
        : Layout.Name;

    public LayoutItemViewModel(LayoutDefinition layout)
    {
        Layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }
}
