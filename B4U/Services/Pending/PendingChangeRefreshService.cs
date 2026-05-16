using B4U.Extensions;
using B4U.Models.Pending;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Services.Pending;

public sealed class PendingChangeRefreshService : IPendingChangeRefreshService
{
    public void ApplyPendingStatuses(
        IList<PendingChangeViewModel> pendingChanges,
        IReadOnlyDictionary<string, PendingChangeStatusInfo> statuses)
    {
        if (statuses == null || statuses.Count == 0)
        {
            return;
        }

        foreach (PendingChangeViewModel change in pendingChanges)
        {
            if (statuses.TryGetValue(change.Change, out PendingChangeStatusInfo? statusInfo))
            {
                change.ApplyStatusInfo(statusInfo);
            }
        }
    }

    public void ReplacePendingChanges(
        IList<PendingChangeViewModel> pendingChanges,
        PendingRefreshSnapshot snapshot)
    {
        List<PendingChangeViewModel> pendingChangeViewModels = snapshot.Changes
            .Select(record => CreatePendingChangeViewModel(record, snapshot))
            .ToList();

        pendingChanges.Clear();
        foreach (PendingChangeViewModel change in pendingChangeViewModels)
        {
            pendingChanges.Add(change);
        }
    }

    public void ReconcilePendingChanges(
        IList<PendingChangeViewModel> pendingChanges,
        PendingRefreshSnapshot snapshot)
    {
        Dictionary<string, PendingChangeViewModel> existingById = pendingChanges
            .Where(change => !string.IsNullOrWhiteSpace(change.Change))
            .ToDictionary(change => change.Change, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingIds = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < snapshot.Changes.Count; index++)
        {
            ChangeRecord record = snapshot.Changes[index];
            if (string.IsNullOrWhiteSpace(record.Change))
            {
                continue;
            }

            incomingIds.Add(record.Change);
            if (existingById.TryGetValue(record.Change, out PendingChangeViewModel? existing))
            {
                ApplySnapshotToChangelist(existing, record, snapshot);
                int currentIndex = pendingChanges.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    pendingChanges.RemoveAt(currentIndex);
                    pendingChanges.Insert(index, existing);
                }
            }
            else
            {
                PendingChangeViewModel created = CreatePendingChangeViewModel(record, snapshot);
                pendingChanges.Insert(index, created);
                existingById[record.Change] = created;
            }
        }

        for (int index = pendingChanges.Count - 1; index >= 0; index--)
        {
            PendingChangeViewModel existing = pendingChanges[index];
            if (!incomingIds.Contains(existing.Change))
            {
                pendingChanges.RemoveAt(index);
            }
        }
    }

    public void ApplySwarmStatuses(
        IList<PendingChangeViewModel> pendingChanges,
        IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?> swarmStatuses)
    {
        foreach (PendingChangeViewModel change in pendingChanges)
        {
            swarmStatuses.TryGetValue(change.Change, out B4U.Models.Swarm.SwarmReviewStatus? swarmStatus);
            change.UpdateSwarmStatus(swarmStatus);
        }
    }

    private static PendingChangeViewModel CreatePendingChangeViewModel(ChangeRecord record, PendingRefreshSnapshot snapshot)
    {
        PendingChangeViewModel vm = new(record);
        ApplySnapshotToChangelist(vm, record, snapshot);
        return vm;
    }

    private static void ApplySnapshotToChangelist(
        PendingChangeViewModel vm,
        ChangeRecord record,
        PendingRefreshSnapshot snapshot)
    {
        vm.UpdateFrom(record);
        string changeId = record.Change ?? string.Empty;
        if (snapshot.StatusInfos.TryGetValue(changeId, out PendingChangeStatusInfo? statusInfo) && statusInfo != null)
        {
            vm.ApplyStatusInfo(statusInfo);
        }
        else
        {
            vm.HasOpened = false;
            vm.HasUnresolved = false;
        }

        snapshot.SwarmStatuses.TryGetValue(changeId, out B4U.Models.Swarm.SwarmReviewStatus? swarmStatus);
        vm.UpdateSwarmStatus(swarmStatus);
    }
}
