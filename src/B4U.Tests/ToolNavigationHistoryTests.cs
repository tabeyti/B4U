using B4U.ViewModels;

namespace B4U.Tests;

public sealed class ToolNavigationHistoryTests
{
    [Fact]
    public void RecordActivation_TracksPreviousToolForQuickSwitch()
    {
        var history = new ToolNavigationHistory();
        var pending = new TestToolViewModel("Pending");
        var diff = new TestToolViewModel("Diff");

        history.RegisterTools([pending, diff]);
        history.RecordActivation(pending);
        history.RecordActivation(diff);

        Assert.Same(diff, history.CurrentTool);
        Assert.Same(pending, history.PreviousTool);
    }

    [Fact]
    public void RecordActivation_TruncatesForwardHistoryAfterNewActivation()
    {
        var history = new ToolNavigationHistory();
        var pending = new TestToolViewModel("Pending");
        var diff = new TestToolViewModel("Diff");
        var historyTool = new TestToolViewModel("History");

        history.RegisterTools([pending, diff, historyTool]);
        history.RecordActivation(pending);
        history.RecordActivation(diff);
        history.RecordActivation(historyTool);

        Assert.True(history.TryMoveBackward(out var previousTool));
        Assert.Same(diff, previousTool);

        history.RecordActivation(pending);

        Assert.Same(pending, history.CurrentTool);
        Assert.Same(diff, history.PreviousTool);
        Assert.True(history.TryMoveForward(out var cycledTool));
        Assert.Same(pending, cycledTool);
    }

    [Fact]
    public void NavigateBackwardAndForward_CycleThroughHistory()
    {
        var history = new ToolNavigationHistory();
        var pending = new TestToolViewModel("Pending");
        var diff = new TestToolViewModel("Diff");
        var historyTool = new TestToolViewModel("History");

        history.RegisterTools([pending, diff, historyTool]);
        history.RecordActivation(pending);
        history.RecordActivation(diff);
        history.RecordActivation(historyTool);

        Assert.True(history.TryMoveBackward(out var firstBack));
        Assert.Same(diff, firstBack);

        Assert.True(history.TryMoveBackward(out var secondBack));
        Assert.Same(pending, secondBack);

        Assert.True(history.TryMoveBackward(out var wrappedBack));
        Assert.Same(historyTool, wrappedBack);

        Assert.True(history.TryMoveForward(out var wrappedForward));
        Assert.Same(pending, wrappedForward);
    }

    [Fact]
    public void BuildSwitcherToolList_OrdersByCurrentThenPriorHistory()
    {
        var history = new ToolNavigationHistory();
        var pending = new TestToolViewModel("Pending");
        var diff = new TestToolViewModel("Diff");
        var historyTool = new TestToolViewModel("History");
        var users = new TestToolViewModel("Users");

        history.RegisterTools([pending, diff, historyTool, users]);
        history.RecordActivation(pending);
        history.RecordActivation(diff);
        history.RecordActivation(historyTool);
        history.RecordActivation(diff);

        IReadOnlyList<ToolViewModelBase> orderedTools = history.BuildSwitcherToolList();

        Assert.Collection(
            orderedTools,
            tool => Assert.Same(diff, tool),
            tool => Assert.Same(historyTool, tool),
            tool => Assert.Same(pending, tool),
            tool => Assert.Same(users, tool));
    }

    private sealed class TestToolViewModel : ToolViewModelBase
    {
        public TestToolViewModel(string id)
        {
            Id = id;
            Title = id;
        }
    }
}
