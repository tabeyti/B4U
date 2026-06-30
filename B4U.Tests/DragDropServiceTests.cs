using B4U.Services;
using B4U.Behaviors;
using B4U.Perforce.Records;
using B4U.ViewModels.Tools.Pending;
using System.Linq;
using Xunit;

namespace B4U.Tests;

public sealed class DragDropServiceTests
{
    [Fact]
    public void ResolveCommonChangeId_WhenDraggedFilesShareChange_ReturnsChange()
    {
        object[] dragged =
        [
            new PendingFileViewModel { DepotFile = "//depot/a.txt", Change = "12345" },
            new PendingFileViewModel { DepotFile = "//depot/b.txt", Change = "12345" }
        ];

        Assert.Equal("12345", DragDropService.ResolveCommonChangeId(dragged));
    }

    [Fact]
    public void ResolveCommonChangeId_WhenDraggedFilesHaveDifferentChanges_ReturnsNull()
    {
        object[] dragged =
        [
            new PendingFileViewModel { DepotFile = "//depot/a.txt", Change = "12345" },
            new PendingFileViewModel { DepotFile = "//depot/b.txt", Change = "99999" }
        ];

        Assert.Null(DragDropService.ResolveCommonChangeId(dragged));
    }

    [Fact]
    public void BuildDragPayload_WhenMultiplePendingChangesAreCaptured_PreservesAllChanges()
    {
        PendingChangeViewModel first = CreateChange("12345");
        PendingChangeViewModel second = CreateChange("67890");

        object[] payload = ListBoxDragSourceBehavior.BuildDragPayload([first, second]);

        Assert.Equal(["12345", "67890"], payload.OfType<PendingChangeViewModel>().Select(change => change.Change));
    }

    private static PendingChangeViewModel CreateChange(string id)
    {
        ChangeRecord record = new()
        {
            Change = id,
            Desc = $"Change {id}",
            User = "alice",
            Client = "workspace"
        };

        return new PendingChangeViewModel(record);
    }
}
