using B4U.ViewModels;
using B4U.Services.Base;

namespace B4U.Tests;

public sealed class ToolPaletteViewModelTests
{
    [Fact]
    public void Open_ShowsAllToolsAndSelectsFirstTool()
    {
        var pending = new TestToolViewModel("Pending");
        var diff = new TestToolViewModel("Diff");
        var palette = new ToolPaletteViewModel(new StubToolPaletteService([pending, diff]));

        palette.Open();

        Assert.True(palette.IsOpen);
        Assert.Equal(2, palette.FilteredTools.Count);
        Assert.Equal(0, palette.SelectedIndex);
        Assert.Same(pending, palette.SelectedTool);
    }

    [Fact]
    public void SearchText_FiltersByTitleOrId()
    {
        var pending = new TestToolViewModel("Pending");
        var revisionGraph = new TestToolViewModel("RevisionGraph", "Revision Graph");
        var palette = new ToolPaletteViewModel(new StubToolPaletteService([pending, revisionGraph]));

        palette.Open();
        palette.SearchText = "graph";

        Assert.Single(palette.FilteredTools);
        Assert.Same(revisionGraph, palette.SelectedTool);
        Assert.False(palette.HasNoMatches);
    }

    [Fact]
    public void SearchText_WithNoMatches_ClearsSelection()
    {
        var palette = new ToolPaletteViewModel(new StubToolPaletteService([new TestToolViewModel("Pending")]));

        palette.Open();
        palette.SearchText = "missing";

        Assert.Empty(palette.FilteredTools);
        Assert.Equal(-1, palette.SelectedIndex);
        Assert.Null(palette.SelectedTool);
        Assert.True(palette.HasNoMatches);
    }

    [Fact]
    public void SelectNextAndPrevious_WrapWithinFilteredTools()
    {
        var pending = new TestToolViewModel("Pending");
        var diff = new TestToolViewModel("Diff");
        var history = new TestToolViewModel("History");
        var palette = new ToolPaletteViewModel(new StubToolPaletteService([pending, diff, history]));

        palette.Open();
        palette.SelectPrevious();
        Assert.Same(history, palette.SelectedTool);

        palette.SelectNext();
        Assert.Same(pending, palette.SelectedTool);
    }

    [Fact]
    public void ConfirmSelection_ActivatesSelectedToolAndCloses()
    {
        var pending = new TestToolViewModel("Pending");
        var diff = new TestToolViewModel("Diff");
        var service = new StubToolPaletteService([pending, diff]);
        var palette = new ToolPaletteViewModel(service);
        ToolViewModelBase? focusRequestedTool = null;
        palette.ToolActivated += tool => focusRequestedTool = tool;

        palette.Open();
        palette.SelectNext();
        palette.ConfirmSelectionCommand.Execute().Subscribe();

        Assert.Same(diff, service.ActivatedTool);
        Assert.Same(diff, focusRequestedTool);
        Assert.False(palette.IsOpen);
    }

    private sealed class StubToolPaletteService : IToolPaletteService
    {
        public StubToolPaletteService(IReadOnlyList<ToolViewModelBase> tools)
        {
            Tools = tools;
        }

        public IReadOnlyList<ToolViewModelBase> Tools { get; }
        public ToolViewModelBase? ActivatedTool { get; private set; }

        public void ActivateTool(ToolViewModelBase tool)
        {
            ActivatedTool = tool;
        }
    }

    private sealed class TestToolViewModel : ToolViewModelBase
    {
        public TestToolViewModel(string id, string? title = null)
        {
            Id = id;
            Title = title ?? id;
        }
    }
}
