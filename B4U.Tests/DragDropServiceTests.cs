using B4U.Services;
using B4U.ViewModels.Tools.Pending;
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
}
