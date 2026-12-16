using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Media;
using B4U.Common;
using B4U.Configuration;
using B4U.UI.Controls;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

/// <summary>
/// Shell launcher categories supported by shell bar surfaces.
/// </summary>
public enum ShellBarCategory
{
    /// <summary>
    /// Saved dock layouts.
    /// </summary>
    Layouts,

    /// <summary>
    /// Built-in dockable tools.
    /// </summary>
    Tools,

    /// <summary>
    /// User-configured external tools.
    /// </summary>
    ExternalTools
}

/// <summary>
/// View model for one shell bar surface such as the header, left rail, or right rail.
/// </summary>
public partial class ShellBarSurfaceViewModel : ViewModelBase
{
    private readonly ShellBarCustomizationState _customizationState;
    private readonly Action? _persistCustomization;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShellBarSurfaceViewModel"/> class.
    /// </summary>
    public ShellBarSurfaceViewModel(
        ShellBarLocation location,
        bool isHorizontal,
        ShellBarCustomizationState? customizationState = null,
        Action? persistCustomization = null)
    {
        Location = location;
        IsHorizontal = isHorizontal;
        _customizationState = customizationState ?? new ShellBarCustomizationState();
        _persistCustomization = persistCustomization;
    }

    /// <summary>
    /// Gets the shell location this surface represents.
    /// </summary>
    public ShellBarLocation Location { get; }

    /// <summary>
    /// Gets a value indicating whether the surface lays out horizontally.
    /// </summary>
    public bool IsHorizontal { get; }

    /// <summary>
    /// Gets a value indicating whether the surface lays out vertically.
    /// </summary>
    public bool IsVertical => !IsHorizontal;

    /// <summary>
    /// Gets whether this surface is the left application rail.
    /// </summary>
    public bool IsLeftRail => Location == ShellBarLocation.Left;

    /// <summary>
    /// Gets whether this surface is the right application rail.
    /// </summary>
    public bool IsRightRail => Location == ShellBarLocation.Right;

    /// <summary>
    /// Gets the category groups shown by this shell surface.
    /// </summary>
    public ObservableCollection<ShellBarGroupViewModel> Groups { get; } = [];

    /// <summary>
    /// Gets the flattened shell entries, including overflow-only separators.
    /// </summary>
    public ObservableCollection<ShellBarSurfaceEntryViewModel> Entries { get; } = [];

    /// <summary>
    /// Gets inline launchers in their customizable surface order.
    /// </summary>
    public ObservableCollection<ShellBarItemViewModel> ToolbarItems { get; } = [];

    /// <summary>
    /// Gets whether this surface has at least one visible category.
    /// </summary>
    public bool HasGroups => Groups.Count > 0;

    /// <summary>
    /// Gets whether this surface has launchers eligible for inline customization.
    /// </summary>
    public bool HasToolbarItems => ToolbarItems.Count > 0;

    /// <summary>
    /// Gets or sets whether this surface should use compact shell styling.
    /// </summary>
    [Reactive] private bool _isCompactMode;

    /// <summary>
    /// Replaces the groups shown on the surface.
    /// </summary>
    public void ReplaceGroups(IReadOnlyList<ShellBarGroupViewModel> groups)
    {
        foreach (ShellBarGroupViewModel group in Groups)
        {
            group.Dispose();
        }

        Groups.Clear();
        Entries.Clear();
        ToolbarItems.Clear();

        bool hasPreviousInlineGroup = false;
        for (int i = 0; i < groups.Count; i++)
        {
            ShellBarGroupViewModel group = groups[i];
            group.ShowSeparator = i > 0;
            group.ShowInlineSeparator = hasPreviousInlineGroup && group.ShowInlineItems;

            if (i > 0)
            {
                Entries.Add(ShellBarSurfaceEntryViewModel.Separator(!group.ShowInlineItems));
            }

            foreach (ShellBarItemViewModel item in group.Items)
            {
                Entries.Add(ShellBarSurfaceEntryViewModel.FromItem(item, !group.ShowInlineItems));
            }

            hasPreviousInlineGroup |= group.ShowInlineItems;
            Groups.Add(group);
        }

        PopulateCustomizedToolbarItems();

        this.RaisePropertyChanged(nameof(HasGroups));
        this.RaisePropertyChanged(nameof(HasToolbarItems));
    }

    /// <summary>
    /// Persists the current stable-key order and hidden launcher set.
    /// </summary>
    [ReactiveCommand]
    private void CommitCustomization()
    {
        HashSet<string> currentKeys = new(StringComparer.Ordinal);
        for (int i = 0; i < ToolbarItems.Count; i++)
        {
            currentKeys.Add(ToolbarItems[i].CustomizationKey);
        }

        List<string> order = new(ToolbarItems.Count + _customizationState.Order.Count);
        for (int i = 0; i < ToolbarItems.Count; i++)
        {
            order.Add(ToolbarItems[i].CustomizationKey);
        }

        for (int i = 0; i < _customizationState.Order.Count; i++)
        {
            string key = _customizationState.Order[i];
            if (!currentKeys.Contains(key))
            {
                order.Add(key);
            }
        }

        List<string> hidden = [];
        for (int i = 0; i < ToolbarItems.Count; i++)
        {
            ShellBarItemViewModel item = ToolbarItems[i];
            if (!item.IsToolbarVisible)
            {
                hidden.Add(item.CustomizationKey);
            }
        }

        for (int i = 0; i < _customizationState.Hidden.Count; i++)
        {
            string key = _customizationState.Hidden[i];
            if (!currentKeys.Contains(key))
            {
                hidden.Add(key);
            }
        }

        _customizationState.Order = order;
        _customizationState.Hidden = hidden;
        _persistCustomization?.Invoke();
    }

    private void PopulateCustomizedToolbarItems()
    {
        List<ShellBarItemViewModel> items = [];
        for (int groupIndex = 0; groupIndex < Groups.Count; groupIndex++)
        {
            ShellBarGroupViewModel group = Groups[groupIndex];
            if (!group.ShowInlineItems)
            {
                continue;
            }

            for (int itemIndex = 0; itemIndex < group.Items.Count; itemIndex++)
            {
                items.Add(group.Items[itemIndex]);
            }
        }

        Dictionary<string, int> orderByKey = new(StringComparer.Ordinal);
        Dictionary<string, int> defaultOrderByKey = new(StringComparer.Ordinal);
        for (int i = 0; i < items.Count; i++)
        {
            defaultOrderByKey.TryAdd(items[i].CustomizationKey, i);
        }

        for (int i = 0; i < _customizationState.Order.Count; i++)
        {
            orderByKey.TryAdd(_customizationState.Order[i], i);
        }

        items.Sort((left, right) =>
        {
            bool hasLeft = orderByKey.TryGetValue(left.CustomizationKey, out int leftIndex);
            bool hasRight = orderByKey.TryGetValue(right.CustomizationKey, out int rightIndex);
            if (hasLeft && hasRight)
            {
                return leftIndex.CompareTo(rightIndex);
            }

            if (hasLeft)
            {
                return -1;
            }

            if (hasRight)
            {
                return 1;
            }

            return defaultOrderByKey[left.CustomizationKey]
                .CompareTo(defaultOrderByKey[right.CustomizationKey]);
        });

        HashSet<string> hiddenKeys = new(_customizationState.Hidden, StringComparer.Ordinal);
        for (int i = 0; i < items.Count; i++)
        {
            ShellBarItemViewModel item = items[i];
            item.IsToolbarVisible = !hiddenKeys.Contains(item.CustomizationKey);
            ToolbarItems.Add(item);
        }
    }
}

/// <summary>
/// Flattened shell bar entry for surfaces that need item and separator metadata in one sequence.
/// </summary>
public sealed class ShellBarSurfaceEntryViewModel
{
    private ShellBarSurfaceEntryViewModel(ShellBarItemViewModel? item, bool isSeparator, bool isOverflowOnly)
    {
        Item = item;
        IsSeparator = isSeparator;
        IsOverflowOnly = isOverflowOnly;
    }

    /// <summary>
    /// Gets the shell item when this entry represents an item.
    /// </summary>
    public ShellBarItemViewModel? Item { get; }

    /// <summary>
    /// Gets a value indicating whether this entry is a separator.
    /// </summary>
    public bool IsSeparator { get; }

    /// <summary>
    /// Gets a value indicating whether this entry should only appear in overflow UI.
    /// </summary>
    public bool IsOverflowOnly { get; }

    /// <summary>
    /// Creates an item entry.
    /// </summary>
    public static ShellBarSurfaceEntryViewModel FromItem(ShellBarItemViewModel item, bool isOverflowOnly) =>
        new(item, isSeparator: false, isOverflowOnly);

    /// <summary>
    /// Creates a separator entry.
    /// </summary>
    public static ShellBarSurfaceEntryViewModel Separator(bool isOverflowOnly) =>
        new(null, isSeparator: true, isOverflowOnly);
}

/// <summary>
/// A category group shown by a shell bar surface.
/// </summary>
public partial class ShellBarGroupViewModel : ViewModelBase, IDisposable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ShellBarGroupViewModel"/> class.
    /// </summary>
    public ShellBarGroupViewModel(
        ShellBarCategory category,
        string title,
        IEnumerable<ShellBarItemViewModel> items,
        bool showInlineItems)
    {
        Category = category;
        Title = title;
        ShowInlineItems = showInlineItems;
        foreach (ShellBarItemViewModel item in items)
        {
            Items.Add(item);
        }
    }

    /// <summary>
    /// Gets the category represented by this group.
    /// </summary>
    public ShellBarCategory Category { get; }

    /// <summary>
    /// Gets the display title for overflow menus.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the items in this group.
    /// </summary>
    public ObservableCollection<ShellBarItemViewModel> Items { get; } = [];

    /// <summary>
    /// Gets whether this group contains visible items.
    /// </summary>
    public bool HasItems => Items.Count > 0;

    /// <summary>
    /// Gets whether this category's items should be rendered inline on the shell bar.
    /// </summary>
    public bool ShowInlineItems { get; }

    /// <summary>
    /// Gets or sets whether a separator should be shown before this group in the inline shell bar.
    /// </summary>
    [Reactive] private bool _showInlineSeparator;

    /// <summary>
    /// Gets or sets whether a separator should be shown before this group.
    /// </summary>
    [Reactive] private bool _showSeparator;

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (ShellBarItemViewModel item in Items)
        {
            item.Dispose();
        }

        Items.Clear();
    }
}

/// <summary>
/// Base class for a launcher item shown in shell bars.
/// </summary>
public abstract partial class ShellBarItemViewModel : ViewModelBase, IDisposable, ICustomizeableToolBarItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ShellBarItemViewModel"/> class.
    /// </summary>
    protected ShellBarItemViewModel(
        string title,
        string toolTip,
        string iconKey,
        ICommand command,
        object? commandParameter,
        string customizationKey)
    {
        Title = title;
        ToolTip = toolTip;
        IconKey = iconKey;
        Command = command;
        CommandParameter = commandParameter;
        CustomizationKey = customizationKey;
    }

    /// <summary>
    /// Gets the item title.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the tooltip text.
    /// </summary>
    public string ToolTip { get; }

    /// <summary>
    /// Gets the app icon resource key.
    /// </summary>
    public string IconKey { get; }

    /// <summary>
    /// Gets the item command.
    /// </summary>
    public ICommand Command { get; }

    /// <summary>
    /// Gets the command parameter.
    /// </summary>
    public object? CommandParameter { get; }

    /// <inheritdoc/>
    public string CustomizationKey { get; }

    /// <inheritdoc/>
    [Reactive] private bool _isToolbarVisible = true;

    /// <inheritdoc/>
    public virtual bool CanHide => true;

    /// <inheritdoc/>
    public virtual bool CanReorder => true;

    /// <summary>
    /// Gets the optional custom icon image.
    /// </summary>
    public virtual IImage? IconSource => null;

    /// <summary>
    /// Gets whether a custom icon image is available.
    /// </summary>
    public bool HasCustomIcon => IconSource != null;

    /// <summary>
    /// Gets the optional icon color.
    /// </summary>
    public virtual string? IconColor => null;

    /// <summary>
    /// Gets the icon color or app brush key used when rendering this item.
    /// </summary>
    public string EffectiveIconColor => IconColor ?? AppBrushKeys.AccentPrimary;

    /// <summary>
    /// Gets whether this item is currently active.
    /// </summary>
    public virtual bool IsActive => false;

    /// <inheritdoc/>
    public virtual void Dispose()
    {
    }
}

/// <summary>
/// Shell launcher item for a saved layout.
/// </summary>
public sealed partial class LayoutShellBarItemViewModel : ShellBarItemViewModel
{
    private readonly LayoutItemViewModel _layout;

    /// <summary>
    /// Initializes a new instance of the <see cref="LayoutShellBarItemViewModel"/> class.
    /// </summary>
    public LayoutShellBarItemViewModel(
        LayoutItemViewModel layout,
        ICommand switchCommand,
        ICommand editCommand,
        ICommand saveCommand,
        ICommand deleteCommand)
        : base(layout.Name, layout.ToolTip, layout.IconKey, switchCommand, layout, $"layout:{layout.Layout.Id}")
    {
        _layout = layout;
        EditCommand = editCommand;
        SaveCommand = saveCommand;
        DeleteCommand = deleteCommand;
        _layout.PropertyChanged += OnLayoutPropertyChanged;
    }

    /// <inheritdoc/>
    public override string? IconColor => _layout.IconColor;

    /// <inheritdoc/>
    public override bool IsActive => _layout.IsActive;

    /// <summary>
    /// Gets the edit layout command.
    /// </summary>
    public ICommand EditCommand { get; }

    /// <summary>
    /// Gets the save layout command.
    /// </summary>
    public ICommand SaveCommand { get; }

    /// <summary>
    /// Gets the delete layout command.
    /// </summary>
    public ICommand DeleteCommand { get; }

    /// <summary>
    /// Gets the command parameter for layout context commands.
    /// </summary>
    public object EditCommandParameter => _layout;

    private void OnLayoutPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LayoutItemViewModel.IsActive))
        {
            this.RaisePropertyChanged(nameof(IsActive));
        }
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _layout.PropertyChanged -= OnLayoutPropertyChanged;
    }
}

/// <summary>
/// Shell launcher item for creating a layout.
/// </summary>
public sealed class CreateLayoutShellBarItemViewModel : ShellBarItemViewModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateLayoutShellBarItemViewModel"/> class.
    /// </summary>
    public CreateLayoutShellBarItemViewModel(ICommand command)
        : base("Create New Layout", "Create New Layout", AppIconKeys.ActionAdd, command, null, "layout:create")
    {
    }
}

/// <summary>
/// Shell launcher item for a built-in tool.
/// </summary>
public sealed class ToolShellBarItemViewModel : ShellBarItemViewModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ToolShellBarItemViewModel"/> class.
    /// </summary>
    public ToolShellBarItemViewModel(ToolViewModelBase tool, ICommand command)
        : base(
            tool.Title,
            tool.Title,
            tool.IconKey,
            command,
            tool,
            string.IsNullOrWhiteSpace(tool.Id) ? $"tool-title:{tool.Title}" : $"tool:{tool.Id}")
    {
    }
}

/// <summary>
/// Shell launcher item for a user-configured external tool.
/// </summary>
public sealed class ExternalToolShellBarItemViewModel : ShellBarItemViewModel
{
    private readonly ToolSidebarExternalToolItemViewModel _tool;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalToolShellBarItemViewModel"/> class.
    /// </summary>
    public ExternalToolShellBarItemViewModel(ToolSidebarExternalToolItemViewModel tool, ICommand command)
        : base(tool.Title, tool.Title, tool.IconKey, command, tool, $"external:{tool.Definition.Id}")
    {
        _tool = tool;
    }

    /// <inheritdoc/>
    public override IImage? IconSource => _tool.IconSource;
}
