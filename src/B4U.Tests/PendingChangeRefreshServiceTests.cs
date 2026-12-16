using B4U.Extensions;
using B4U.Models.Pending;
using B4U.Perforce.Records;
using B4U.Services.Pending;
using B4U.ViewModels.Tools.Pending;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace B4U.Tests;

public class PendingChangeRefreshServiceTests
{
    [Fact]
    public void ReplacePendingChanges_ReplacesCollectionWithSnapshotOrder()
    {
        PendingChangeRefreshService service = new();
        List<PendingChangeViewModel> changes =
        [
            CreateChange("1001", "Old", 1)
        ];

        PendingRefreshSnapshot snapshot = CreateSnapshot(
        [
            CreateRecord("1002", "New2", 2),
            CreateRecord("1003", "New3", 3)
        ]);

        service.ReplacePendingChanges(changes, snapshot);

        Assert.Equal(["1002", "1003"], changes.Select(change => change.Change));
    }

    [Fact]
    public void ReconcilePendingChanges_PreservesExistingInstancesWhenIdsMatch()
    {
        PendingChangeRefreshService service = new();
        PendingChangeViewModel existing = CreateChange("1001", "Before", 1);
        List<PendingChangeViewModel> changes = [existing];

        PendingRefreshSnapshot snapshot = CreateSnapshot([CreateRecord("1001", "After", 2)]);

        service.ReconcilePendingChanges(changes, snapshot);

        Assert.Single(changes);
        Assert.Same(existing, changes[0]);
        Assert.Equal("After", changes[0].Description);
        Assert.Equal(2, changes[0].ChangeRecord.Time);
    }

    [Fact]
    public void ApplyPendingStatuses_UpdatesFlagsForMatchedIds()
    {
        PendingChangeRefreshService service = new();
        List<PendingChangeViewModel> changes = [CreateChange("1001", "Test", 1)];
        Dictionary<string, PendingChangeStatusInfo> statuses = new(StringComparer.OrdinalIgnoreCase)
        {
            ["1001"] = new PendingChangeStatusInfo
            {
                ChangeId = "1001",
                HasOpened = true,
                HasUnresolved = true
            }
        };

        service.ApplyPendingStatuses(changes, statuses);

        Assert.True(changes[0].HasOpened);
        Assert.True(changes[0].HasUnresolved);
    }

    private static PendingRefreshSnapshot CreateSnapshot(IReadOnlyList<ChangeRecord> records)
    {
        return new PendingRefreshSnapshot
        {
            Changes = records,
            StatusInfos = new Dictionary<string, PendingChangeStatusInfo>(StringComparer.OrdinalIgnoreCase),
            SwarmStatuses = new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>(StringComparer.OrdinalIgnoreCase)
        };
    }

    private static PendingChangeViewModel CreateChange(string id, string description, long time)
    {
        return new PendingChangeViewModel(CreateRecord(id, description, time));
    }

    private static ChangeRecord CreateRecord(string id, string description, long time)
    {
        return new ChangeRecord
        {
            Change = id,
            Desc = description,
            Time = time,
            User = "alice",
            Client = "ws-main"
        };
    }
}
