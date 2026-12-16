using System.Windows.Input;
using B4U.Configuration;
using B4U.Common;
using B4U.ViewModels;
using Xunit;

namespace B4U.Tests;

public sealed class ShellBarSurfaceViewModelTests
{
    [Fact]
    public void ReplaceGroups_FlattensInlineAndOverflowOnlyEntries()
    {
        var surface = new ShellBarSurfaceViewModel(ShellBarLocation.HeaderStatus, isHorizontal: true);
        var inlineItem1 = new TestShellBarItem("Inline 1");
        var inlineItem2 = new TestShellBarItem("Inline 2");
        var overflowItem = new TestShellBarItem("Overflow");

        surface.ReplaceGroups(
        [
            new ShellBarGroupViewModel(ShellBarCategory.Tools, "Tools", [inlineItem1, inlineItem2], showInlineItems: true),
            new ShellBarGroupViewModel(ShellBarCategory.ExternalTools, "External Tools", [overflowItem], showInlineItems: false)
        ]);

        Assert.True(surface.HasGroups);
        Assert.Equal(4, surface.Entries.Count);
        Assert.Same(inlineItem1, surface.Entries[0].Item);
        Assert.False(surface.Entries[0].IsOverflowOnly);
        Assert.Same(inlineItem2, surface.Entries[1].Item);
        Assert.False(surface.Entries[1].IsOverflowOnly);
        Assert.True(surface.Entries[2].IsSeparator);
        Assert.True(surface.Entries[2].IsOverflowOnly);
        Assert.Same(overflowItem, surface.Entries[3].Item);
        Assert.True(surface.Entries[3].IsOverflowOnly);
        Assert.Equal([inlineItem1, inlineItem2], surface.ToolbarItems);
    }

    [Fact]
    public void ReplaceGroups_AppliesStableOrderAndVisibility_AndCommitRetainsUnknownKeys()
    {
        var state = new ShellBarCustomizationState
        {
            Order = ["tool:b", "missing", "tool:a"],
            Hidden = ["tool:a", "missing-hidden"]
        };
        int persistCount = 0;
        var surface = new ShellBarSurfaceViewModel(
            ShellBarLocation.Left,
            isHorizontal: false,
            state,
            () => persistCount++);
        var itemA = new TestShellBarItem("A", "tool:a");
        var itemB = new TestShellBarItem("B", "tool:b");

        surface.ReplaceGroups(
        [
            new ShellBarGroupViewModel(ShellBarCategory.Tools, "Tools", [itemA, itemB], showInlineItems: true)
        ]);

        Assert.Equal([itemB, itemA], surface.ToolbarItems);
        Assert.True(itemB.IsToolbarVisible);
        Assert.False(itemA.IsToolbarVisible);

        surface.ToolbarItems.Move(0, 1);
        itemA.IsToolbarVisible = true;
        itemB.IsToolbarVisible = false;
        ((ICommand)surface.CommitCustomizationCommand).Execute(null);

        Assert.Equal(1, persistCount);
        Assert.Equal(["tool:a", "tool:b", "missing"], state.Order);
        Assert.Equal(["tool:b", "missing-hidden"], state.Hidden);
    }

    private sealed class TestShellBarItem : ShellBarItemViewModel
    {
        public TestShellBarItem(string title, string? customizationKey = null)
            : base(
                title,
                title,
                AppIconKeys.ActionAdd,
                NoOpCommand.Instance,
                null,
                customizationKey ?? $"test:{title}")
        {
        }
    }

    private sealed class NoOpCommand : ICommand
    {
        public static readonly NoOpCommand Instance = new();

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter)
        {
        }
    }
}
