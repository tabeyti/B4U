using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Service for managing local change groups (assigning/removing pending changelists to/from groups).
/// </summary>
public class ChangeGroupService : IChangeGroupService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly UserSettings _userSettings;
    private readonly Func<PendingViewModel?> _pendingViewModelAccessor;

    public ChangeGroupService(
        ILogger logger,
        PerforceService perforceService,
        UserSettings userSettings,
        Func<PendingViewModel?> pendingViewModelAccessor)
    {
        _logger = logger;
        _perforceService = perforceService;
        _userSettings = userSettings;
        _pendingViewModelAccessor = pendingViewModelAccessor;
    }

    /// <inheritdoc />
    public Task<CommandResult> RemoveChangesFromGroupsAsync(IReadOnlyList<string> changeIds)
    {
        if (changeIds == null || changeIds.Count == 0)
            return Task.FromResult(new CommandResult { Success = false, Message = "No changes provided." });

        try
        {
            var port = _perforceService.Port ?? string.Empty;
            var user = _perforceService.User ?? string.Empty;
            var client = _perforceService.Client ?? string.Empty;

            int removedCount = 0;

            // Remove from all groups in the current connection
            foreach (var group in _userSettings.ChangeGroups)
            {
                if (!string.Equals(group.ConnectionKey.Server, port, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(group.ConnectionKey.User, user, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(group.ConnectionKey.Client, client, StringComparison.OrdinalIgnoreCase))
                    continue;

                var initialCount = group.ChangeIds.Count;
                group.ChangeIds.RemoveAll(cid => changeIds.Contains(cid));
                removedCount += initialCount - group.ChangeIds.Count;

                if (initialCount != group.ChangeIds.Count)
                    group.UpdatedUtc = DateTime.UtcNow;
            }

            if (removedCount > 0)
            {
                _userSettings.Save();

                // Refresh the pending changes view
                var pendingVm = _pendingViewModelAccessor();
                if (pendingVm != null)
                {
                    pendingVm.ChangeGroups.InitializeFromSettings();
                    pendingVm.RefreshUnifiedList();
                }
            }

            return Task.FromResult(new CommandResult
            {
                Success = true,
                Message = $"Removed {removedCount} change assignments from groups.",
                AffectedCount = removedCount
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to remove changes from groups");
            return Task.FromResult(new CommandResult { Success = false, Message = "Remove from groups failed", Exception = ex });
        }
    }

    /// <inheritdoc />
    public Task<CommandResult> AssignChangesToGroupAsync(string groupId, IReadOnlyList<string> changeIds)
    {
        if (string.IsNullOrWhiteSpace(groupId) || changeIds == null || changeIds.Count == 0)
            return Task.FromResult(new CommandResult { Success = false, Message = "Invalid group or changes." });

        try
        {
            var group = _userSettings.ChangeGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.OrdinalIgnoreCase));
            if (group == null)
                return Task.FromResult(new CommandResult { Success = false, Message = $"Group '{groupId}' not found." });

            // Validate same connection
            var port = _perforceService.Port ?? string.Empty;
            var user = _perforceService.User ?? string.Empty;
            var client = _perforceService.Client ?? string.Empty;
            if (!string.Equals(group.ConnectionKey.Server, port, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(group.ConnectionKey.User, user, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(group.ConnectionKey.Client, client, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new CommandResult { Success = false, Message = "Cannot assign CLs across different Connection+Client." });
            }

            List<string> normalizedChangeIds = changeIds
                .Where(cid => !string.IsNullOrWhiteSpace(cid))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            List<string> groupableChangeIds = normalizedChangeIds
                .Where(cid => !string.Equals(cid, PendingChangeViewModel.DefaultChangeId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            int skippedDefaultCount = normalizedChangeIds.Count - groupableChangeIds.Count;

            if (groupableChangeIds.Count == 0)
            {
                return Task.FromResult(new CommandResult
                {
                    Success = false,
                    Message = "The default changelist cannot be assigned to groups."
                });
            }
            var groupableSet = new HashSet<string>(groupableChangeIds, StringComparer.OrdinalIgnoreCase);

            // Enforce single membership: remove from any other group in same connection
            foreach (var other in _userSettings.ChangeGroups)
            {
                if (other.Id == group.Id) continue;
                if (!string.Equals(other.ConnectionKey.Server, port, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(other.ConnectionKey.User, user, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(other.ConnectionKey.Client, client, StringComparison.OrdinalIgnoreCase))
                    continue;
                other.ChangeIds.RemoveAll(cid => groupableSet.Contains(cid));
            }

            // Add to target group
            foreach (var cid in groupableChangeIds)
            {
                if (!group.ChangeIds.Any(existing => string.Equals(existing, cid, StringComparison.OrdinalIgnoreCase)))
                    group.ChangeIds.Add(cid);
            }
            group.UpdatedUtc = DateTime.UtcNow;

            _userSettings.Save();

            // Refresh the pending changes view to show updated groups
            // TODO: I do not like this. I hate it. Why does our service have a viewmodel?
            // Actionable debt: this service reaches into PendingViewModel so persisted group
            // changes appear immediately. Replace the accessor with a narrow change-group
            // projection/refresh target, preserving unified-list ordering and selection in tests.
            var pendingVm = _pendingViewModelAccessor();
            if (pendingVm != null)
            {
                pendingVm.ChangeGroups.InitializeFromSettings();
                pendingVm.RefreshUnifiedList();
            }

            // Create refresh plan to update the pending changes view
            var refreshPlan = new RefreshPlan();
            foreach (var changeId in groupableChangeIds)
            {
                refreshPlan.AddBoth(changeId);
                refreshPlan.AddPendingList(changeId);
            }

            string message = skippedDefaultCount > 0
                ? $"Assigned {groupableChangeIds.Count} change(s) to '{group.Title}'. Skipped default changelist."
                : $"Assigned {groupableChangeIds.Count} change(s) to '{group.Title}'.";

            return Task.FromResult(new CommandResult
            {
                Success = true,
                Message = message,
                Refresh = refreshPlan
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to assign changes to group {GroupId}", groupId);
            return Task.FromResult(new CommandResult { Success = false, Message = "Assign to group failed", Exception = ex });
        }
    }
}
