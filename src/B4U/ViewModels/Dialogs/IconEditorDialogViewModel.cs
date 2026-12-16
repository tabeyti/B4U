using Avalonia;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using B4U.Common;
using B4U.Configuration;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Represents a single icon override entry in the icon editor.
/// </summary>
public partial class IconOverrideItem : ViewModelBase
{
    /// <summary>
    /// The AppIcon.* resource key.
    /// </summary>
    public string ResourceKey { get; }

    /// <summary>
    /// Display-friendly name (e.g., "Action.Save" from "AppIcon.Action.Save").
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// Category grouping (e.g., "Action", "Tool", "Status").
    /// </summary>
    public string Category { get; }

    /// <summary>
    /// The default mdi-* value from AppIconResources.axaml.
    /// </summary>
    public string DefaultValue { get; }

    /// <summary>
    /// The user-selected mdi-* override, or empty if using default.
    /// </summary>
    [Reactive] private string _overrideValue = string.Empty;

    /// <summary>
    /// The effective icon value (override if set, otherwise default).
    /// </summary>
    public string EffectiveValue => string.IsNullOrWhiteSpace(OverrideValue) ? DefaultValue : OverrideValue;

    /// <summary>
    /// Whether this key has a user override.
    /// </summary>
    public bool HasOverride => !string.IsNullOrWhiteSpace(OverrideValue);

    public IconOverrideItem(string resourceKey, string defaultValue)
    {
        ResourceKey = resourceKey;
        DefaultValue = defaultValue;

        string stripped = resourceKey.Replace("AppIcon.", "");
        DisplayName = stripped;
        int dotIndex = stripped.IndexOf('.');
        Category = dotIndex > 0 ? stripped[..dotIndex] : "Other";
    }
}

/// <summary>
/// ViewModel for the Icon Editor dialog.
/// Provides editing of AppIcon.* overrides stored in UserSettings.UiCustomization.Icons.
/// </summary>
public partial class IconEditorDialogViewModel : DialogViewModelBase
{
    private readonly UserSettings _userSettings;
    private readonly IUiCustomizationService _uiCustomizationService;

    // ── Icon Overrides ────────────────────────────────────────────────
    public ObservableCollection<IconOverrideItem> IconItems { get; } = new();
    public ObservableCollection<IconOverrideItem> FilteredIconItems { get; } = new();
    [Reactive] private string _iconSearchQuery = string.Empty;
    [Reactive] private IconOverrideItem? _selectedIconItem;

    // ── Icon Picker ───────────────────────────────────────────────────
    [Reactive] private bool _isIconPickerOpen;
    [Reactive] private string _iconPickerSearchQuery = string.Empty;
    public ObservableCollection<string> PagedPickerIcons { get; } = new();
    private readonly ObservableCollection<string> _allFilteredPickerIcons = new();
    [Reactive] private int _iconPickerPage = 1;
    private const int IconPickerPageSize = 48;
    [Reactive] private int _iconPickerTotalCount;
    [Reactive] private bool _canGoToPreviousIconPage;
    [Reactive] private bool _canGoToNextIconPage;

    // ── State ─────────────────────────────────────────────────────────
    [Reactive] private bool _hasUnsavedChanges;

    public IconEditorDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        UserSettings userSettings,
        IUiCustomizationService uiCustomizationService)
        : base(logger, notificationService)
    {
        _userSettings = userSettings;
        _uiCustomizationService = uiCustomizationService;

        LoadIconItems();

        // Icon search filtering
        this.WhenAnyValue(x => x.IconSearchQuery)
            .Throttle(TimeSpan.FromMilliseconds(150))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => FilterIconItems());

        // Icon picker search
        this.WhenAnyValue(x => x.IconPickerSearchQuery)
            .Throttle(TimeSpan.FromMilliseconds(150))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ =>
            {
                IconPickerPage = 1;
                UpdateFilteredPickerIcons();
            });
    }

    // ── Save / Reset ──────────────────────────────────────────────────

    [ReactiveCommand]
    private void SaveOverrides()
    {
        // Sync overrides to UserSettings
        _userSettings.UiCustomization.Icons.Clear();
        foreach (var item in IconItems.Where(i => i.HasOverride))
        {
            _userSettings.UiCustomization.Icons[item.ResourceKey] = item.OverrideValue;
        }

        _userSettings.Save();

        // Re-apply icon overrides to Avalonia resources
        _uiCustomizationService.ReapplyAll();

        HasUnsavedChanges = false;
        _ = _notificationService.NotifySuccess("Icon overrides saved.");
    }

    [ReactiveCommand]
    private void ResetAllOverrides()
    {
        foreach (var item in IconItems)
        {
            if (item.HasOverride)
            {
                item.OverrideValue = string.Empty;
            }
        }

        HasUnsavedChanges = true;
    }

    // ── Icon Items ────────────────────────────────────────────────────

    private void LoadIconItems()
    {
        IconItems.Clear();
        var iconKeys = GetAllAppIconKeys();
        var overrides = _userSettings.UiCustomization.Icons;

        foreach ((string key, string defaultVal) in iconKeys)
        {
            var item = new IconOverrideItem(key, defaultVal);

            if (overrides.TryGetValue(key, out string? ov) && !string.IsNullOrWhiteSpace(ov))
            {
                item.OverrideValue = ov;
            }

            item.WhenAnyValue(x => x.OverrideValue)
                .Skip(1)
                .Subscribe(_ =>
                {
                    HasUnsavedChanges = true;
                    item.RaisePropertyChanged(nameof(IconOverrideItem.HasOverride));
                    item.RaisePropertyChanged(nameof(IconOverrideItem.EffectiveValue));
                });

            IconItems.Add(item);
        }

        FilterIconItems();
    }

    private void FilterIconItems()
    {
        FilteredIconItems.Clear();
        string query = IconSearchQuery?.Trim() ?? string.Empty;

        foreach (var item in IconItems)
        {
            if (string.IsNullOrEmpty(query) ||
                item.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.ResourceKey.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.EffectiveValue.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                FilteredIconItems.Add(item);
            }
        }
    }

    // ── Icon Picker ───────────────────────────────────────────────────

    [ReactiveCommand]
    private void OpenIconPicker(IconOverrideItem? item)
    {
        if (item == null) return;

        SelectedIconItem = item;
        IconPickerSearchQuery = string.Empty;
        IconPickerPage = 1;
        UpdateFilteredPickerIcons();
        IsIconPickerOpen = true;
    }

    [ReactiveCommand]
    private void SelectPickerIcon(string? mdiValue)
    {
        if (string.IsNullOrEmpty(mdiValue) || SelectedIconItem == null) return;

        SelectedIconItem.OverrideValue = mdiValue;
        IsIconPickerOpen = false;
        HasUnsavedChanges = true;

        // Live preview: apply immediately to Avalonia resources
        var app = Application.Current;
        if (app != null)
        {
            app.Resources[SelectedIconItem.ResourceKey] = mdiValue;
        }
    }

    [ReactiveCommand]
    private void ClearIconOverride(IconOverrideItem? item)
    {
        if (item == null) return;

        item.OverrideValue = string.Empty;
        HasUnsavedChanges = true;

        // Remove from app resources so DynamicResource falls back to default
        Application.Current?.Resources.Remove(item.ResourceKey);
    }

    [ReactiveCommand]
    private void CloseIconPicker()
    {
        IsIconPickerOpen = false;
    }

    [ReactiveCommand]
    private void PreviousIconPickerPage()
    {
        if (IconPickerPage > 1)
        {
            IconPickerPage--;
            UpdatePagedPickerIcons();
        }
    }

    [ReactiveCommand]
    private void NextIconPickerPage()
    {
        int maxPage = (int)Math.Ceiling((double)_allFilteredPickerIcons.Count / IconPickerPageSize);
        if (IconPickerPage < maxPage)
        {
            IconPickerPage++;
            UpdatePagedPickerIcons();
        }
    }

    private void UpdateFilteredPickerIcons()
    {
        _allFilteredPickerIcons.Clear();
        var icons = IconService.SearchIcons(IconPickerSearchQuery);
        foreach (var icon in icons)
        {
            _allFilteredPickerIcons.Add(icon);
        }

        IconPickerTotalCount = _allFilteredPickerIcons.Count;
        UpdatePagedPickerIcons();
    }

    private void UpdatePagedPickerIcons()
    {
        PagedPickerIcons.Clear();

        int startIndex = (IconPickerPage - 1) * IconPickerPageSize;
        if (startIndex >= _allFilteredPickerIcons.Count && _allFilteredPickerIcons.Count > 0)
        {
            IconPickerPage = 1;
            startIndex = 0;
        }

        int endExclusive = Math.Min(startIndex + IconPickerPageSize, _allFilteredPickerIcons.Count);
        for (int i = startIndex; i < endExclusive; i++)
        {
            PagedPickerIcons.Add(_allFilteredPickerIcons[i]);
        }

        int maxPage = Math.Max(1, (int)Math.Ceiling((double)_allFilteredPickerIcons.Count / IconPickerPageSize));
        CanGoToPreviousIconPage = IconPickerPage > 1;
        CanGoToNextIconPage = IconPickerPage < maxPage;
    }

    // ── Helpers ───────────────────────────────────────────────────────

    /// <summary>
    /// Gets all AppIcon.* keys with their default mdi-* values from AppIconResources.
    /// </summary>
    private static List<(string Key, string DefaultValue)> GetAllAppIconKeys()
    {
        var result = new List<(string, string)>();
        var fields = typeof(AppIconKeys).GetFields(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        foreach (var field in fields)
        {
            if (field.FieldType == typeof(string) && field.GetValue(null) is string key)
            {
                // Resolve the default value from app resources
                string defaultVal = ThemeResourceResolver.ResolveIcon(key);
                result.Add((key, defaultVal));
            }
        }
        result.Sort((a, b) => string.Compare(a.Item1, b.Item1, StringComparison.OrdinalIgnoreCase));
        return result;
    }
}
