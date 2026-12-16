using B4U.Models;
using B4U.Services;
using B4U.Services.Tools;
using B4U.ViewModels;

namespace B4U.Tests;

public sealed class ToolCatalogServiceTests
{
    [Fact]
    public void GetSidebarTools_ReturnsConfiguredToolsInShellOrder()
    {
        var nav = new TestToolViewModel("Nav");
        var bookmarks = new TestToolViewModel("Bookmarks");
        var pending = new TestToolViewModel("Pending");
        var users = new TestToolViewModel("Users");
        var streams = new TestToolViewModel("Streams");
        var labels = new TestToolViewModel("Labels");
        var workspaces = new TestToolViewModel("Workspaces");
        var search = new TestToolViewModel("Search");
        var history = new TestToolViewModel("History");
        var resolve = new TestToolViewModel("Resolve");
        var commandLog = new TestToolViewModel("CommandLog");
        var diff = new TestToolViewModel("Diff");
        var blame = new TestToolViewModel("Blame");
        var changeDetails = new TestToolViewModel("ChangeDetails");

        var catalog = CreateCatalog(nav, bookmarks, pending, users, streams, labels, workspaces, search, history, resolve, commandLog, diff, blame, changeDetails);

        IReadOnlyList<ToolViewModelBase> sidebarTools = catalog.GetSidebarTools();

        Assert.Collection(
            sidebarTools,
            tool => Assert.Same(nav, tool),
            tool => Assert.Same(bookmarks, tool),
            tool => Assert.Same(pending, tool),
            tool => Assert.Same(users, tool),
            tool => Assert.Same(streams, tool),
            tool => Assert.Same(labels, tool),
            tool => Assert.Same(workspaces, tool),
            tool => Assert.Same(search, tool),
            tool => Assert.Same(history, tool),
            tool => Assert.Same(resolve, tool),
            tool => Assert.Same(commandLog, tool),
            tool => Assert.Equal("RevisionGraph", tool.Id),
            tool => Assert.Equal("TimeLapse", tool.Id),
            tool => Assert.Same(diff, tool),
            tool => Assert.Same(blame, tool),
            tool => Assert.Same(changeDetails, tool),
            tool => Assert.Equal("CodeReview", tool.Id),
            tool => Assert.Equal("MergeCopy", tool.Id));
    }

    [Fact]
    public void GetDefaultLayoutTools_SeparatesPrimaryAndSecondaryDockDefinitions()
    {
        var nav = new TestToolViewModel("Nav");
        var bookmarks = new TestToolViewModel("Bookmarks");
        var pending = new TestToolViewModel("Pending");
        var users = new TestToolViewModel("Users");
        var streams = new TestToolViewModel("Streams");
        var labels = new TestToolViewModel("Labels");
        var workspaces = new TestToolViewModel("Workspaces");
        var search = new TestToolViewModel("Search");
        var history = new TestToolViewModel("History");
        var resolve = new TestToolViewModel("Resolve");
        var commandLog = new TestToolViewModel("CommandLog");
        var diff = new TestToolViewModel("Diff");
        var blame = new TestToolViewModel("Blame");
        var changeDetails = new TestToolViewModel("ChangeDetails");

        var catalog = CreateCatalog(nav, bookmarks, pending, users, streams, labels, workspaces, search, history, resolve, commandLog, diff, blame, changeDetails);

        IReadOnlyList<ToolViewModelBase> primaryTools =
            catalog.GetDefaultLayoutTools(ToolCatalogService.PrimaryToolDockId);
        IReadOnlyList<ToolViewModelBase> secondaryTools =
            catalog.GetDefaultLayoutTools(ToolCatalogService.SecondaryToolDockId);

        Assert.Contains(resolve, primaryTools);
        Assert.Contains(pending, primaryTools);
        Assert.Equal(4, secondaryTools.Count);
        Assert.Same(diff, secondaryTools[0]);
        Assert.Same(blame, secondaryTools[1]);
        Assert.Same(changeDetails, secondaryTools[2]);
        Assert.Equal("CodeReview", secondaryTools[3].Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyStandardDockingCapabilities_UsesConfiguredFloatingPolicy(bool allowFloatingWindows)
    {
        var nav = new TestToolViewModel("Nav") { CanPin = false, CanFloat = !allowFloatingWindows };
        var bookmarks = new TestToolViewModel("Bookmarks");
        var pending = new TestToolViewModel("Pending");
        var users = new TestToolViewModel("Users");
        var streams = new TestToolViewModel("Streams");
        var labels = new TestToolViewModel("Labels");
        var workspaces = new TestToolViewModel("Workspaces");
        var search = new TestToolViewModel("Search");
        var history = new TestToolViewModel("History");
        var resolve = new TestToolViewModel("Resolve");
        var commandLog = new TestToolViewModel("CommandLog");
        var diff = new TestToolViewModel("Diff");
        var blame = new TestToolViewModel("Blame");
        var changeDetails = new TestToolViewModel("ChangeDetails");

        var catalog = CreateCatalog(nav, bookmarks, pending, users, streams, labels, workspaces, search, history, resolve, commandLog, diff, blame, changeDetails);

        catalog.ApplyStandardDockingCapabilities(allowFloatingWindows);

        Assert.All(catalog.DockableTools, definition =>
        {
            Assert.True(definition.Tool.CanPin);
            Assert.Equal(allowFloatingWindows, definition.Tool.CanFloat);
        });
    }

    private static ToolCatalogService CreateCatalog(
        ToolViewModelBase nav,
        ToolViewModelBase bookmarks,
        ToolViewModelBase pending,
        ToolViewModelBase users,
        ToolViewModelBase streams,
        ToolViewModelBase labels,
        ToolViewModelBase workspaces,
        ToolViewModelBase search,
        ToolViewModelBase history,
        ToolViewModelBase resolve,
        ToolViewModelBase commandLog,
        ToolViewModelBase diff,
        ToolViewModelBase blame,
        ToolViewModelBase changeDetails,
        ToolViewModelBase? codeReview = null,
        ToolViewModelBase? mergeCopy = null,
        ToolViewModelBase? revisionGraph = null,
        ToolViewModelBase? timeLapse = null)
    {
        codeReview ??= new TestToolViewModel("CodeReview");
        mergeCopy ??= new TestToolViewModel("MergeCopy");
        revisionGraph ??= new TestToolViewModel("RevisionGraph");
        timeLapse ??= new TestToolViewModel("TimeLapse");
        return new ToolCatalogService(
            [
                CreateDefinition(nav, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(bookmarks, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(pending, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(users, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(streams, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(labels, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(workspaces, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(search, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(history, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(resolve, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(commandLog, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(revisionGraph, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(timeLapse, ToolCatalogService.PrimaryToolDockId),
                CreateDefinition(diff, ToolCatalogService.SecondaryToolDockId),
                CreateDefinition(blame, ToolCatalogService.SecondaryToolDockId),
                CreateDefinition(changeDetails, ToolCatalogService.SecondaryToolDockId),
                CreateDefinition(codeReview, ToolCatalogService.SecondaryToolDockId),
                CreateDefinition(mergeCopy, ToolCatalogService.PrimaryToolDockId),
            ]);
    }

    private static DockableToolDefinition CreateDefinition(ToolViewModelBase tool, string defaultDockId) =>
        new(tool.Id, () => tool, showInSidebar: true, includeInDefaultLayout: true, defaultDockId);

    private sealed class TestToolViewModel : ToolViewModelBase
    {
        public TestToolViewModel(string id)
        {
            Id = id;
            Title = id;
        }
    }
}
