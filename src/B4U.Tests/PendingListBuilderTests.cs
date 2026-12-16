using B4U.Configuration;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Services.Pending;
using B4U.ViewModels.Tools.Pending;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Xunit;

namespace B4U.Tests;

public class PendingListBuilderTests
{
    [Fact]
    public void GetSortedGroups_ByDateDescending_UsesLatestMemberTime()
    {
        PendingChangeViewModel older = CreateChange("1001", "Older", "ws-main", 10);
        PendingChangeViewModel newer = CreateChange("1002", "Newer", "ws-main", 20);
        PendingChangeViewModel newest = CreateChange("1003", "Newest", "ws-main", 30);

        ChangeGroupItemViewModel groupA = CreateGroup("A", "1001", "1002");
        ChangeGroupItemViewModel groupB = CreateGroup("B", "1003");

        List<ChangeGroupItemViewModel> sorted = PendingListBuilder.GetSortedGroups(
            PendingSortMode.ByDateDescending,
            [groupA, groupB],
            [older, newer, newest]);

        Assert.Equal("B", sorted[0].Title);
        Assert.Equal("A", sorted[1].Title);
    }

    [Fact]
    public void GetFilteredAndSortedGroupChanges_AppliesWorkspaceAndDescriptionFilters()
    {
        PendingChangeViewModel match = CreateChange("1001", "Fix bug in parser", "ws-main", 10);
        PendingChangeViewModel wrongWorkspace = CreateChange("1002", "Fix bug in parser", "ws-other", 20);
        PendingChangeViewModel wrongText = CreateChange("1003", "Refactor formatter", "ws-main", 30);

        ChangeGroupItemViewModel group = CreateGroup("Group", "1001", "1002", "1003");

        List<PendingChangeViewModel> filtered = PendingListBuilder.GetFilteredAndSortedGroupChanges(
            PendingSortMode.Alphabetical,
            group,
            [match, wrongWorkspace, wrongText],
            descriptionFilter: "fix",
            filterByCurrentWorkspace: true,
            currentWorkspace: "ws-main",
            defaultChangeId: PendingChangeViewModel.DefaultChangeId);

        Assert.Single(filtered);
        Assert.Equal("1001", filtered[0].Change);
    }

    [Fact]
    public void GetFilteredAndSortedUngroupedChanges_ExcludesGroupedAndDefault()
    {
        PendingChangeViewModel grouped = CreateChange("1001", "Alpha", "ws-main", 30);
        PendingChangeViewModel ungroupedA = CreateChange("1002", "Zulu", "ws-main", 20);
        PendingChangeViewModel ungroupedB = CreateChange("1003", "Beta", "ws-main", 10);
        PendingChangeViewModel defaultChange = CreateChange(PendingChangeViewModel.DefaultChangeId, "Default", "ws-main", 40);

        List<PendingChangeViewModel> result = PendingListBuilder.GetFilteredAndSortedUngroupedChanges(
            PendingSortMode.Alphabetical,
            [grouped, ungroupedA, ungroupedB, defaultChange],
            groupedChangeIds: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "1001" },
            descriptionFilter: string.Empty,
            filterByCurrentWorkspace: false,
            currentWorkspace: string.Empty,
            defaultChangeId: PendingChangeViewModel.DefaultChangeId);

        Assert.Equal(["1003", "1002"], result.Select(change => change.Change));
    }

    private static PendingChangeViewModel CreateChange(string id, string description, string workspace, long time)
    {
        ChangeRecord record = new()
        {
            Change = id,
            Desc = description,
            Client = workspace,
            Time = time,
            User = "alice"
        };

        return new PendingChangeViewModel(record);
    }

    private static ChangeGroupItemViewModel CreateGroup(string title, params string[] changeIds)
    {
        ChangeGroup model = new()
        {
            Id = $"group-{title}",
            Title = title,
            BorderColor = "#4472C4",
            ChangeIds = changeIds.ToList()
        };

        string tempPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-usersettings.json");
        return new ChangeGroupItemViewModel(model, new UserSettings(tempPath));
    }
}
