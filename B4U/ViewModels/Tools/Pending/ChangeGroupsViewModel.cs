using ReactiveUI.SourceGenerators;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Services.Base;
using Avalonia.Media;
using B4U.Services;
using Splat;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools.Pending;

/// <summary>
/// Manages the collection of user-defined changelist groups.
/// Handles CRUD operations for groups and persistence to UserSettings.
/// </summary>
public partial class ChangeGroupsViewModel : ViewModelBase
{
    private readonly ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly UserSettings _userSettings;
    private readonly PerforceService _perforceService;
    private CommandRelayManager? _commandRelayManager;
    private CommandRelayManager CommandRelayManager => _commandRelayManager ??= Splat.Locator.Current.GetService<CommandRelayManager>()!;

    public ObservableCollection<ChangeGroupItemViewModel> Groups { get; } = new();

    [Reactive] private ChangeGroupItemViewModel? _selectedGroup;

	private readonly IDialogService _dialogService;

    public ChangeGroupsViewModel(
        ILogger logger,
        INotificationService notificationService,
		IDialogService dialogService,
        UserSettings userSettings,
        PerforceService perforceService)
    {
        _logger = logger;
        _notificationService = notificationService;
        _userSettings = userSettings;
        _perforceService = perforceService;
		_dialogService = dialogService;


		InitializeFromSettings();
    }

    public void InitializeFromSettings()
    {
        // Preserve existing expansion states by group ID
        var existingStates = Groups.ToDictionary(g => g.Id, g => g.IsExpanded);
        bool settingsChanged = false;
        
        Groups.Clear();
        foreach (var cg in _userSettings.ChangeGroups)
        {
            int removedDefaultCount = cg.ChangeIds.RemoveAll(cid =>
                string.Equals(cid, PendingChangeViewModel.DefaultChangeId, StringComparison.OrdinalIgnoreCase));
            if (removedDefaultCount > 0)
            {
                cg.UpdatedUtc = DateTime.UtcNow;
                settingsChanged = true;
            }

            // Only show groups matching current connection
            if (MatchesCurrentConnection(cg.ConnectionKey))
            {
                var viewModel = new ChangeGroupItemViewModel(cg);
                
                // Restore expansion state if it existed before
                if (existingStates.TryGetValue(cg.Id, out var wasExpanded))
                {
                    viewModel.IsExpanded = wasExpanded;
                }
                else
                {
                    // Default to expanded for new groups
                    viewModel.IsExpanded = true;
                }
                
                Groups.Add(viewModel);
            }
        }

        if (settingsChanged)
        {
            _userSettings.Save();
        }
    }

    [ReactiveCommand]
    private async Task NewChangeGroup()
    {
        // Show the create change group dialog with validation
        var result = await _dialogService.ShowCreateChangeGroupDialogAsync(title => ValidateGroupTitle(title));

        if (result == null || !result.IsConfirmed)
        {
            _logger.Debug("Create change group dialog cancelled");
            return;
        }

        var key = CurrentConnectionKey();

        var model = new ChangeGroup
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = result.GroupName,
            BorderColor = result.GroupColor,
            ConnectionKey = key,
        };

        _userSettings.ChangeGroups.Add(model);
        _userSettings.Save();

        var vm = new ChangeGroupItemViewModel(model);
        Groups.Add(vm);

        _selectedGroup = vm;

        await _notificationService.NotifySuccess($"Created change group '{result.GroupName}'.");
    }

    [ReactiveCommand]
    private async Task EditChangeGroup(ChangeGroupItemViewModel? group = null)
    {
        var targetGroup = group ?? _selectedGroup;
        if (targetGroup == null)
        {
            await _notificationService.NotifyWarning("No group selected for editing.");
            return;
        }

        try
        {
            // Get the model to access description
            var groupModel = _userSettings.ChangeGroups.FirstOrDefault(g => g.Id == targetGroup.Id);
            if (groupModel == null)
            {
                await _notificationService.NotifyWarning("Group not found.");
                return;
            }

            // Show the edit dialog with validation that excludes the current group
            var result = await _dialogService.ShowEditChangeGroupDialogAsync(
                targetGroup.Id,
                targetGroup.Title,
                groupModel.Description ?? string.Empty,
                groupModel.BorderColor,
                title => ValidateGroupTitle(title, targetGroup.Id));

            if (result == null || !result.IsConfirmed)
            {
                _logger.Debug("Edit change group dialog cancelled");
                return;
            }

            // Update the model
            groupModel.Title = result.GroupName;
            groupModel.Description = result.Description;
            groupModel.BorderColor = result.GroupColor;
            groupModel.UpdatedUtc = DateTime.UtcNow;
            _userSettings.Save();

            // Update the view model
            targetGroup.Title = result.GroupName;
            targetGroup.BorderColor = Color.Parse(result.GroupColor).ToHsv();

            await _notificationService.NotifySuccess($"Updated change group '{result.GroupName}'.");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to edit change group {GroupId}", targetGroup?.Id);
            await _notificationService.NotifyError("Failed to edit change group.", "Edit Error");
        }
    }

    [ReactiveCommand]
    private async Task RenameChangeGroup(string newTitle)
    {
        if (_selectedGroup == null)
        {
            await _notificationService.NotifyWarning("No group selected for rename.");
            return;
        }

        if (string.IsNullOrWhiteSpace(newTitle))
        {
            await _notificationService.NotifyWarning("Group name cannot be empty.");
            return;
        }

        try
        {
            var oldTitle = _selectedGroup.Title;
            
            // Validate uniqueness within current connection scope
            var validationResult = ValidateGroupTitle(newTitle, _selectedGroup.Id);
            if (!validationResult.IsValid)
            {
                await _notificationService.NotifyWarning(validationResult.ErrorMessage);
                return;
            }

            // Update the model
            var groupModel = _userSettings.ChangeGroups.FirstOrDefault(g => g.Id == _selectedGroup.Id);
            if (groupModel != null)
            {
                groupModel.Title = newTitle;
                groupModel.UpdatedUtc = DateTime.UtcNow;
                _userSettings.Save();
            }

            // Update the view model
            _selectedGroup.Title = newTitle;

            await _notificationService.NotifySuccess($"Renamed group from '{oldTitle}' to '{newTitle}'.");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to rename change group {GroupId}", _selectedGroup?.Id);
            await _notificationService.NotifyError("Failed to rename change group.", "Rename Error");
        }
    }

    /// <summary>
    /// Validates that a group title is unique within the current connection scope.
    /// </summary>
    public (bool IsValid, string ErrorMessage) ValidateGroupTitle(string title, string? excludeGroupId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            return (false, "Group name cannot be empty.");

        if (title.Length > 100)
            return (false, "Group name cannot exceed 100 characters.");

        var key = CurrentConnectionKey();
        var existingGroup = _userSettings.ChangeGroups.FirstOrDefault(g => 
            g.Id != excludeGroupId &&
            string.Equals(g.Title, title, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(g.ConnectionKey.Server, key.Server, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(g.ConnectionKey.User, key.User, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(g.ConnectionKey.Client, key.Client, StringComparison.OrdinalIgnoreCase));

        if (existingGroup != null)
            return (false, $"A group named '{title}' already exists in this connection.");

        return (true, string.Empty);
    }

    [ReactiveCommand]
    private async Task SetGroupBorderColor(string hexColor)
    {
        if (_selectedGroup == null)
        {
            await _notificationService.NotifyWarning("No group selected for color change.");
            return;
        }

        if (string.IsNullOrWhiteSpace(hexColor))
        {
            await _notificationService.NotifyWarning("Invalid color value.");
            return;
        }

        try
        {
            // Validate hex color format
            if (!IsValidHexColor(hexColor))
            {
                await _notificationService.NotifyWarning("Color must be in #RRGGBB format (e.g., #FF0000).");
                return;
            }

            // Update the model
            var groupModel = _userSettings.ChangeGroups.FirstOrDefault(g => g.Id == _selectedGroup.Id);
            if (groupModel != null)
            {
                groupModel.BorderColor = hexColor;
                groupModel.UpdatedUtc = DateTime.UtcNow;
                _userSettings.Save();
            }

            // Update the view model
            _selectedGroup.BorderColor = Color.Parse(hexColor).ToHsv();

            await _notificationService.NotifySuccess($"Updated border color for group '{_selectedGroup.Title}'.");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to set border color for change group {GroupId}", _selectedGroup?.Id);
            await _notificationService.NotifyError("Failed to set border color.", "Color Error");
        }
    }

    /// <summary>
    /// Validates that the provided string is a valid hex color in #RRGGBB format.
    /// </summary>
    private static bool IsValidHexColor(string hexColor)
    {
        if (string.IsNullOrEmpty(hexColor) || hexColor.Length != 7 || !hexColor.StartsWith("#"))
            return false;

        for (int i = 1; i < hexColor.Length; i++)
        {
            if (!IsHexDigit(hexColor[i]))
                return false;
        }

        return true;
    }

    private static bool IsHexDigit(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
    }

    [ReactiveCommand]
    private async Task DeleteChangeGroup(ChangeGroupItemViewModel group)
    {
        try
        {
            var groupToDelete = group;
            var changeIds = groupToDelete.ChangeIds.ToList();
            var groupTitle = groupToDelete.Title;

            // Remove the group from settings
            var groupModel = _userSettings.ChangeGroups.FirstOrDefault(g => g.Id == groupToDelete.Id);
            if (groupModel != null)
            {
                _userSettings.ChangeGroups.Remove(groupModel);
                _userSettings.Save();
            }

            // Remove from UI
            Groups.Remove(groupToDelete);
            if (_selectedGroup == groupToDelete)
                _selectedGroup = null;

            // Notify success - changes automatically go back to ungrouped
            var message = changeIds.Count > 0 
                ? $"Deleted group '{groupTitle}' and returned {changeIds.Count} change(s) to ungrouped list."
                : $"Deleted empty group '{groupTitle}'.";

            await _notificationService.NotifySuccess(message);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to delete change group {GroupId}", _selectedGroup?.Id);
            await _notificationService.NotifyError("Failed to delete change group.", "Delete Error");
        }
    }

    [ReactiveCommand]
    public async Task RemoveChangesFromGroup(ChangeGroupItemViewModel group)
    {
        try
        {
            var changeIds = group.ChangeIds.ToList();

            var res = await CommandRelayManager.RemoveChangesFromGroupsAsync(changeIds);

            if (!res.Success)
                throw new Exception("Failed to ungroup changes");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to ungroup all changes for {Title}", group.Title);
            await _notificationService.NotifyError("Failed to ungroup changes from  group.", "Ungroup Error");
        }
    }

    private bool MatchesCurrentConnection(ConnectionKey key)
    {
        // Be lenient if perforce connection is not yet set
        if (string.IsNullOrWhiteSpace(_perforceService.Port) ||
            string.IsNullOrWhiteSpace(_perforceService.User) ||
            string.IsNullOrWhiteSpace(_perforceService.Client)) return true;

        return string.Equals(key.Server, _perforceService.Port, StringComparison.OrdinalIgnoreCase)
            && string.Equals(key.User, _perforceService.User, StringComparison.OrdinalIgnoreCase)
            && string.Equals(key.Client, _perforceService.Client, StringComparison.OrdinalIgnoreCase);
    }

    public ConnectionKey CurrentConnectionKey() => new()
    {
        Server = _perforceService.Port ?? string.Empty,
        User = _perforceService.User ?? string.Empty,
        Client = _perforceService.Client ?? string.Empty,
    };

    public ChangeGroupItemViewModel? GetById(string groupId) => 
        Groups.FirstOrDefault(g => g.Id == groupId);
}
