using B4U.Perforce.Records;
using B4U.Services.Workflows;

namespace B4U.Tests;

public sealed class ToolNavigationServiceTests
{
    [Fact]
    public void ResolveNavigatorDepotPath_UsesDepotFileForFileRecords()
    {
        FStatRecord record = new()
        {
            DepotFile = "//depot/main/file.txt"
        };

        string resolved = ToolNavigationService.ResolveNavigatorDepotPath(record, "//depot/main/fallback");

        Assert.Equal("//depot/main/file.txt", resolved);
    }

    [Fact]
    public void ResolveNavigatorDepotPath_UsesDirForDirectoryRecords()
    {
        FStatRecord record = new()
        {
            Dir = "//depot/main/folder"
        };

        string resolved = ToolNavigationService.ResolveNavigatorDepotPath(record, "//depot/main/fallback");

        Assert.Equal("//depot/main/folder", resolved);
    }
}
