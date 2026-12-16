using B4U.Perforce.Records;
using B4U.Services;
using B4U.ViewModels.Tools.Pending;
using System;

namespace B4U.Tests;

public sealed class ChangelistContextMenuSubmitPolicyTests
{
    [Fact]
    public void CanSubmitPendingChange_WhenNumberedOpenedClean_ReturnsTrue()
    {
        PendingChangeViewModel change = CreateChange("123");
        change.HasOpened = true;

        Assert.True(ChangelistContextMenuService.CanSubmitPendingChange(change));
    }

    [Theory]
    [InlineData("default")]
    [InlineData("0")]
    public void CanSubmitPendingChange_WhenDefaultChange_ReturnsFalse(string changeId)
    {
        PendingChangeViewModel change = CreateChange(changeId);
        change.HasOpened = true;

        Assert.False(ChangelistContextMenuService.CanSubmitPendingChange(change));
    }

    [Fact]
    public void CanSubmitPendingChange_WhenNoOpenedFiles_ReturnsFalse()
    {
        PendingChangeViewModel change = CreateChange("123");

        Assert.False(ChangelistContextMenuService.CanSubmitPendingChange(change));
    }

    [Fact]
    public void CanSubmitPendingChange_WhenUnresolved_ReturnsFalse()
    {
        PendingChangeViewModel change = CreateChange("123");
        change.HasOpened = true;
        change.HasUnresolved = true;

        Assert.False(ChangelistContextMenuService.CanSubmitPendingChange(change));
    }

    [Fact]
    public void CanSubmitPendingChange_WhenOutOfDate_ReturnsFalse()
    {
        PendingChangeViewModel change = CreateChange("123");
        change.HasOpened = true;
        change.HasOutOfDate = true;

        Assert.False(ChangelistContextMenuService.CanSubmitPendingChange(change));
    }

    [Fact]
    public void CanUndoSubmittedChange_WhenSingleHistoryRowWithChange_ReturnsTrue()
    {
        var row = new B4U.ViewModels.Tools.HistoryTreeRowViewModel(new ChangeRecord
        {
            Change = "123",
            User = "user",
            Client = "workspace"
        });

        Assert.True(ChangelistContextMenuService.CanUndoSubmittedChange([row]));
    }

    [Fact]
    public void CanUndoSubmittedChange_WhenMultipleHistoryRows_ReturnsFalse()
    {
        var first = new B4U.ViewModels.Tools.HistoryTreeRowViewModel(new ChangeRecord { Change = "123" });
        var second = new B4U.ViewModels.Tools.HistoryTreeRowViewModel(new ChangeRecord { Change = "124" });

        Assert.False(ChangelistContextMenuService.CanUndoSubmittedChange([first, second]));
    }

    private static PendingChangeViewModel CreateChange(string changeId)
    {
        return new PendingChangeViewModel(new ChangeRecord
        {
            Change = changeId,
            Client = "workspace",
            User = "user",
            Desc = "Test changelist"
        });
    }

    [Fact]
    public void BuildChangelistNumberClipboardText_FiltersEmptyAndUsesNewLines()
    {
        string result = ChangelistContextMenuService.BuildChangelistNumberClipboardText(["123", "", "  ", "456"]);

        Assert.Equal("123" + Environment.NewLine + "456", result);
    }
}
