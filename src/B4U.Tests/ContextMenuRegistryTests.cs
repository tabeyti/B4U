using B4U.Models.ContextMenus;
using B4U.Services.ContextMenus;

namespace B4U.Tests;

public sealed class ContextMenuRegistryTests
{
    [Fact]
    public void NavigatorDepotCommands_PreserveExpectedIdsAndDoNotIncludeShowInNavigator()
    {
        var registry = new ContextMenuRegistry();

        IReadOnlyList<ContextMenuCommandDescriptor> commands = registry.GetCommands(ContextMenuContext.NavigatorDepot);
        string[] ids = commands.Select(command => command.Id).ToArray();

        Assert.Contains("navigator.checkout", ids);
        Assert.Contains("navigator.checkoutAndOpen", ids);
        Assert.Contains("navigator.showInHistory", ids);
        Assert.Contains("navigator.showInRevisionGraph", ids);
        Assert.Contains("navigator.copyDepotPath", ids);
        Assert.Contains("navigator.copyLocalPaths", ids);
        Assert.DoesNotContain("navigator.showInNavigator", ids);
    }

    [Fact]
    public void SharedFileCommandGroups_PreserveContextSpecificIds()
    {
        var registry = new ContextMenuRegistry();

        string[] openedIds = registry.GetCommands(ContextMenuContext.PendingOpenedFile)
            .Select(command => command.Id)
            .ToArray();
        string[] shelvedIds = registry.GetCommands(ContextMenuContext.PendingShelvedFile)
            .Select(command => command.Id)
            .ToArray();
        string[] submittedIds = registry.GetCommands(ContextMenuContext.SubmittedChangeFile)
            .Select(command => command.Id)
            .ToArray();

        Assert.Contains("pending.opened.showInNavigator", openedIds);
        Assert.Contains("pending.opened.copyLocalPaths", openedIds);
        Assert.Contains("pending.shelved.showInNavigator", shelvedIds);
        Assert.Contains("pending.shelved.copyDepotPaths", shelvedIds);
        Assert.Contains("submitted.file.showInNavigator", submittedIds);
        Assert.Contains("submitted.file.copyLocalPaths", submittedIds);
    }
}
