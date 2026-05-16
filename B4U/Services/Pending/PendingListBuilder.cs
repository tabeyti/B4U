using B4U.ViewModels.Tools.Pending;
using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Services.Pending;

/// <summary>
/// Builds sorted and filtered pending-change projections for grouped and ungrouped sections.
/// </summary>
public static class PendingListBuilder
{
    public static List<ChangeGroupItemViewModel> GetSortedGroups(
        PendingSortMode sortMode,
        IReadOnlyList<ChangeGroupItemViewModel> groups,
        IReadOnlyList<PendingChangeViewModel> pendingChanges)
    {
        Dictionary<string, PendingChangeViewModel> changesById = pendingChanges
            .Where(change => !string.IsNullOrWhiteSpace(change.Change))
            .ToDictionary(change => change.Change, StringComparer.OrdinalIgnoreCase);

        return sortMode switch
        {
            PendingSortMode.Alphabetical => groups
                .OrderBy(group => group.Title, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            PendingSortMode.ByDateDescending => groups
                .OrderByDescending(group => GetGroupLatestChangeTime(group, changesById))
                .ToList(),
            PendingSortMode.ByDateAscending => groups
                .OrderBy(group => GetGroupEarliestChangeTime(group, changesById))
                .ToList(),
            _ => groups.ToList()
        };
    }

    public static List<PendingChangeViewModel> GetFilteredAndSortedGroupChanges(
        PendingSortMode sortMode,
        ChangeGroupItemViewModel group,
        IReadOnlyList<PendingChangeViewModel> pendingChanges,
        string descriptionFilter,
        bool filterByCurrentWorkspace,
        string currentWorkspace,
        string defaultChangeId)
    {
        Dictionary<string, PendingChangeViewModel> changesById = pendingChanges
            .Where(change => !string.IsNullOrWhiteSpace(change.Change))
            .ToDictionary(change => change.Change, StringComparer.OrdinalIgnoreCase);

        List<PendingChangeViewModel> changes = group.ChangeIds
            .Select(changeId => changesById.TryGetValue(changeId, out PendingChangeViewModel? change) ? change : null)
            .Where(change => change != null
                && !IsDefaultChangeId(change.Change, defaultChangeId)
                && MatchesFilters(change, descriptionFilter, filterByCurrentWorkspace, currentWorkspace))
            .Select(change => change!)
            .ToList();

        return SortChanges(sortMode, changes);
    }

    public static List<PendingChangeViewModel> GetFilteredAndSortedUngroupedChanges(
        PendingSortMode sortMode,
        IReadOnlyList<PendingChangeViewModel> pendingChanges,
        IReadOnlySet<string> groupedChangeIds,
        string descriptionFilter,
        bool filterByCurrentWorkspace,
        string currentWorkspace,
        string defaultChangeId)
    {
        List<PendingChangeViewModel> changes = pendingChanges
            .Where(change => !IsDefaultChangeId(change.Change, defaultChangeId)
                && !groupedChangeIds.Contains(change.Change)
                && MatchesFilters(change, descriptionFilter, filterByCurrentWorkspace, currentWorkspace))
            .ToList();

        return SortChanges(sortMode, changes);
    }

    private static long GetGroupLatestChangeTime(
        ChangeGroupItemViewModel group,
        IReadOnlyDictionary<string, PendingChangeViewModel> changesById)
    {
        IEnumerable<long> times = group.ChangeIds
            .Select(changeId => changesById.TryGetValue(changeId, out PendingChangeViewModel? change) ? change : null)
            .Where(change => change != null)
            .Select(change => change!.ChangeRecord.Time);
        return times.Any() ? times.Max() : 0;
    }

    private static long GetGroupEarliestChangeTime(
        ChangeGroupItemViewModel group,
        IReadOnlyDictionary<string, PendingChangeViewModel> changesById)
    {
        IEnumerable<long> times = group.ChangeIds
            .Select(changeId => changesById.TryGetValue(changeId, out PendingChangeViewModel? change) ? change : null)
            .Where(change => change != null)
            .Select(change => change!.ChangeRecord.Time);
        return times.Any() ? times.Min() : long.MaxValue;
    }

    private static List<PendingChangeViewModel> SortChanges(PendingSortMode sortMode, List<PendingChangeViewModel> changes)
    {
        return sortMode switch
        {
            PendingSortMode.Alphabetical => changes
                .OrderBy(change => change.Description, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            PendingSortMode.ByDateDescending => changes
                .OrderByDescending(change => change.ChangeRecord.Time)
                .ToList(),
            PendingSortMode.ByDateAscending => changes
                .OrderBy(change => change.ChangeRecord.Time)
                .ToList(),
            _ => changes
        };
    }

    private static bool MatchesFilters(
        PendingChangeViewModel change,
        string descriptionFilter,
        bool filterByCurrentWorkspace,
        string currentWorkspace)
    {
        if (filterByCurrentWorkspace)
        {
            string changeWorkspace = change.ChangeRecord?.Client ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(currentWorkspace) &&
                !string.Equals(changeWorkspace, currentWorkspace, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(descriptionFilter))
        {
            return true;
        }

        string filter = descriptionFilter.Trim();
        if (change.Description?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)
        {
            return true;
        }

        return change.Change?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true;
    }

    private static bool IsDefaultChangeId(string? changeId, string defaultChangeId)
    {
        return string.Equals(changeId, defaultChangeId, StringComparison.OrdinalIgnoreCase);
    }
}
