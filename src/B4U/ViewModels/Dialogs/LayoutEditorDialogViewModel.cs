using Avalonia.Media;
using B4U.Common;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// View model for creating or editing a layout definition.
/// Provides name, description, icon, and color selection with validation.
/// </summary>
public partial class LayoutEditorDialogViewModel : DialogViewModelBase
{
    private readonly Func<string, string?, (bool IsValid, string ErrorMessage)>? _nameValidator;
    private readonly ObservableCollection<string> _allFilteredIcons = new();

    /// <summary>
    /// Whether this dialog is in edit mode (vs create mode).
    /// </summary>
    [Reactive] private bool _isEditMode = false;

    /// <summary>
    /// The ID of the layout being edited (only set in edit mode).
    /// </summary>
    public string? LayoutId { get; private set; }

    /// <summary>
    /// The name of the layout.
    /// </summary>
    [Reactive] private string _layoutName = string.Empty;

    /// <summary>
    /// Optional description for the layout.
    /// </summary>
    [Reactive] private string _description = string.Empty;

    /// <summary>
    /// Whether to make this the default layout.
    /// </summary>
    [Reactive] private bool _isDefault = false;

    /// <summary>
    /// The selected icon key.
    /// </summary>
    [Reactive] private string _selectedIconKey = AppIconKeys.EntityLayout;

    /// <summary>
    /// The HSV color for the ColorPicker binding.
    /// </summary>
    [Reactive] private HsvColor _hsvColor = Color.Parse("#4472C4").ToHsv();

    /// <summary>
    /// The icon color as hex string (computed from HsvColor).
    /// </summary>
    public string IconColor => HsvColor.ToRgb().ToString();

    /// <summary>
    /// Search query for filtering icons.
    /// </summary>
    [Reactive] private string _iconSearchQuery = string.Empty;

    /// <summary>
    /// Whether the icon picker flyout is open.
    /// </summary>
    [Reactive] private bool _isIconPickerOpen = false;

    /// <summary>
    /// Icons for the current page in the picker.
    /// </summary>
    public ObservableCollection<string> PagedIcons { get; } = new();

    [Reactive] private int _currentPage = 1;
    [Reactive] private int _pageSize = 48;
    [Reactive] private int _totalCount = 0;

    /// <summary>
    /// Total count of available icons.
    /// </summary>
    public int TotalIconCount => IconService.AvailableIcons.Count;

    public LayoutEditorDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null)
        : base(logger, notificationService)
    {
        _nameValidator = nameValidator;

        // Notify IconColor changes when HsvColor changes
        this.WhenAnyValue(x => x.HsvColor)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(IconColor)));

        // Update filtered icons when search query changes
        this.WhenAnyValue(x => x.IconSearchQuery)
            .Throttle(TimeSpan.FromMilliseconds(150))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ =>
            {
                CurrentPage = 1;
                UpdateFilteredIcons();
            });

        this.WhenAnyValue(x => x.PageSize)
            .Subscribe(_ =>
            {
                CurrentPage = 1;
                UpdatePagedIcons();
            });

        // Initialize with default icons
        UpdateFilteredIcons();
    }

    private void UpdateFilteredIcons()
    {
        _allFilteredIcons.Clear();
        var icons = IconService.SearchIcons(IconSearchQuery);
        foreach (var icon in icons)
        {
            _allFilteredIcons.Add(icon);
        }

        TotalCount = _allFilteredIcons.Count;
        UpdatePagedIcons();
    }

    private void UpdatePagedIcons()
    {
        PagedIcons.Clear();

        if (PageSize <= 0)
        {
            return;
        }

        int startIndex = (CurrentPage - 1) * PageSize;
        if (startIndex >= _allFilteredIcons.Count)
        {
            CurrentPage = 1;
            startIndex = 0;
        }

        int endExclusive = Math.Min(startIndex + PageSize, _allFilteredIcons.Count);
        for (int i = startIndex; i < endExclusive; i++)
        {
            PagedIcons.Add(_allFilteredIcons[i]);
        }
    }

    /// <summary>
    /// Selects an icon and closes the picker.
    /// </summary>
    [ReactiveCommand]
    private void SelectIcon(string? iconKey)
    {
        if (!string.IsNullOrEmpty(iconKey))
        {
            SelectedIconKey = iconKey;
            IsIconPickerOpen = false;
        }
    }

    /// <summary>
    /// Opens the icon picker flyout.
    /// </summary>
    [ReactiveCommand]
    private void OpenIconPicker()
    {
        IconSearchQuery = string.Empty;
        CurrentPage = 1;
        UpdateFilteredIcons();
        IsIconPickerOpen = true;
    }

    [ReactiveCommand]
    private void LoadPage(int pageNumber)
    {
        CurrentPage = pageNumber;
        UpdatePagedIcons();
    }

    /// <summary>
    /// Populates the dialog with existing layout data for editing.
    /// </summary>
    public void PopulateForEdit(LayoutDefinition layout)
    {
        if (layout == null) return;

        LayoutId = layout.Id;
        LayoutName = layout.Name;
        Description = layout.Description;
        SelectedIconKey = layout.IconKey;
        IsDefault = layout.IsDefault;
        IsEditMode = true;

        // Parse the hex color to HsvColor
        try
        {
            HsvColor = Color.Parse(layout.IconColor).ToHsv();
        }
        catch
        {
            _logger.Warning("Failed to parse icon color {Color}, using default", layout.IconColor);
        }
    }

    protected override Task<bool> ValidateAsync()
    {
        // Validate layout name
        if (string.IsNullOrWhiteSpace(LayoutName))
        {
            _ = _notificationService.NotifyWarning("Layout name is required.");
            return Task.FromResult(false);
        }

        if (LayoutName.Length > 50)
        {
            _ = _notificationService.NotifyWarning("Layout name must be 50 characters or less.");
            return Task.FromResult(false);
        }

        // Check for duplicate names via external validator
        if (_nameValidator != null)
        {
            var (isValid, errorMessage) = _nameValidator(LayoutName, LayoutId);
            if (!isValid)
            {
                _ = _notificationService.NotifyWarning(errorMessage);
                return Task.FromResult(false);
            }
        }

        _logger.Debug("Layout validation passed for: {LayoutName}, Icon: {IconKey}, Color: {IconColor}",
            LayoutName, SelectedIconKey, IconColor);
        return Task.FromResult(true);
    }
}

/// <summary>
/// Result data returned from the LayoutEditorDialog.
/// </summary>
public class LayoutEditorDialogResult
{
    public bool IsConfirmed { get; set; }
    public string LayoutName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconKey { get; set; } = string.Empty;
    public string IconColor { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}
