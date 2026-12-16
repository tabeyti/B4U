using System.Collections.ObjectModel;
using ReactiveUI.SourceGenerators;
using B4U.ViewModels.Tools.Pending;
using System;
using ReactiveUI;
using Avalonia.Media;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools.Pending;

/// <summary>
/// Base interface for items that can appear in the changelist browser list.
/// This includes both group headers and individual changelist entries.
/// </summary>
public interface IPendingListItem
{
    /// <summary>
    /// Type of item in the browser list
    /// </summary>
    ChangelistBrowserItemType ItemType { get; }
    
    /// <summary>
    /// Display text for the item
    /// </summary>
    string DisplayText { get; }
    
    /// <summary>
    /// Whether this item is currently selected
    /// </summary>
    bool IsSelected { get; set; }

}

/// <summary>
/// Types of items that can appear in the changelist browser
/// </summary>
public enum ChangelistBrowserItemType
{
    /// <summary>
    /// A group header that can contain multiple changelists
    /// </summary>
    GroupHeader,
    
    /// <summary>
    /// An individual pending changelist
    /// </summary>
    Changelist,
    
    /// <summary>
    /// Ungrouped changelists section header
    /// </summary>
    UngroupedHeader
}

/// <summary>
/// Represents a group header in the changelist browser
/// </summary>
public partial class ChangeGroupItemEntry : ViewModelBase, IPendingListItem
{
    public ChangelistBrowserItemType ItemType => ChangelistBrowserItemType.GroupHeader;
    
    public string DisplayText => ChangeGroupItem.Title;
    
    [Reactive] private bool _isSelected;
    [Reactive] private bool _isExpanded = true;
    [Reactive] private HsvColor _hsvColor = new(0, 0, 0, 1);
    
    /// <summary>
    /// The underlying changelist group data
    /// </summary>
    public ChangeGroupItemViewModel ChangeGroupItem { get; }
    
    /// <summary>
    /// Changelist entries that belong to this group
    /// </summary>
    public ObservableCollection<ChangelistBrowserEntry> Changelists { get; } = new();
    
    /// <summary>
    /// Reference to parent ViewModel for accessing IsViewingOtherUser
    /// </summary>
    private readonly PendingViewModel _parentViewModel;
    
    /// <summary>
    /// Whether viewing another user's changes (for hiding group UI)
    /// </summary>
    public bool IsViewingOtherUser => _parentViewModel.IsViewingOtherUser;

    public ChangeGroupItemEntry(ChangeGroupItemViewModel changelistGroup, PendingViewModel parentViewModel)
    {
        ChangeGroupItem = changelistGroup;
        _parentViewModel = parentViewModel;
        
        // Sync expansion state with underlying model
        IsExpanded = changelistGroup.IsExpanded;
        HsvColor = changelistGroup.BorderColor;

        // Subscribe to BorderColor changes from the underlying model
        changelistGroup.WhenAnyValue(x => x.BorderColor)
            .Subscribe(color => HsvColor = color);
        
        // Forward IsViewingOtherUser changes
        _parentViewModel.WhenAnyValue(x => x.IsViewingOtherUser)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(IsViewingOtherUser)));
    }    
    
    /// <summary>
    /// Toggle expansion state and update underlying model
    /// </summary>
    [ReactiveCommand]
    public void ToggleExpansion()
    {
        IsExpanded = !IsExpanded;
        ChangeGroupItem.IsExpanded = IsExpanded;
        
        // Notify parent to refresh the unified list
        ExpandedChanged?.Invoke();
    }
    
    /// <summary>
    /// Event fired when expansion state changes
    /// </summary>
    public event Action? ExpandedChanged;

    [ReactiveCommand]
    private async Task CreateNewChangelistInGroup()
    {
        await _parentViewModel.CreateNewChangelistInGroup(ChangeGroupItem);
    }

    [ReactiveCommand]
    private async Task EditGroup()
    {
        _parentViewModel.ChangeGroups.EditChangeGroupCommand.Execute(ChangeGroupItem).Subscribe();
        await Task.CompletedTask;
    }

    [ReactiveCommand]
    private async Task DeleteGroup()
    {
        _parentViewModel.ChangeGroups.DeleteChangeGroupCommand.Execute(ChangeGroupItem).Subscribe();
        await Task.CompletedTask;
    }

    [ReactiveCommand]
    private async Task UngroupAllChanges()
    {
        _parentViewModel.ChangeGroups.RemoveChangesFromGroupCommand.Execute(ChangeGroupItem).Subscribe();
        await Task.CompletedTask;
    }
}

/// <summary>
/// Represents an individual changelist entry in the browser
/// </summary>
public partial class ChangelistBrowserEntry : ViewModelBase, IPendingListItem
{
    public ChangelistBrowserItemType ItemType => ChangelistBrowserItemType.Changelist;
    
    public string DisplayText => Changelist.Change;
    
    [Reactive] private bool _isSelected;

    /// <summary>
    /// The underlying changelist data
    /// </summary>
    public PendingChangeViewModel Changelist { get; }
    
    /// <summary>
    /// Parent group if this changelist belongs to a group, null if ungrouped
    /// </summary>
    private readonly ChangeGroupItemEntry? _parentGroup;
    
    /// <summary>
    /// Reference to parent ViewModel for accessing commands and state
    /// </summary>
    private readonly PendingViewModel _parentViewModel;
    
    public bool IsGrouped => _parentGroup != null;
    public bool IsDefaultChangelist => Changelist.IsDefaultChangelist;
    public ChangeGroupItemEntry? ParentGroup => _parentGroup;
    
    /// <summary>
    /// Whether viewing another user's changes
    /// </summary>
    public bool IsViewingOtherUser => _parentViewModel.IsViewingOtherUser;
    
    public ChangelistBrowserEntry(
        PendingChangeViewModel changelist,
        PendingViewModel parentViewModel,
        ChangeGroupItemEntry? parentGroup = null)
    {
        Changelist = changelist;
        _parentViewModel = parentViewModel;
        _parentGroup = parentGroup;
        
        // Forward IsViewingOtherUser changes
        _parentViewModel.WhenAnyValue(x => x.IsViewingOtherUser)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(IsViewingOtherUser)));
    }
}
