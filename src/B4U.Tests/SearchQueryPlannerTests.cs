using B4U.Models.Search;
using B4U.Services;
using B4U.Services.Tools;

namespace B4U.Tests;

public class SearchQueryPlannerTests
{
    [Fact]
    public void ExactChange_IsFast_AndUsesExactCommand()
    {
        var planner = new SearchQueryPlanner();

        SearchQueryPlan plan = planner.Plan(new SearchQuery
        {
            ChangeIds = ["12345"],
            Scope = SearchScope.EntireDepot
        });

        Assert.Equal(SearchCost.Fast, plan.Cost);
        Assert.Contains("-m", plan.Commands[0].Arguments);
        Assert.Contains("//...@=12345", plan.Commands[0].Arguments);
    }

    [Fact]
    public void BoundedPathRange_IsFast()
    {
        var planner = new SearchQueryPlanner();

        SearchQueryPlan plan = planner.Plan(new SearchQuery
        {
            Scope = SearchScope.ExplicitDepotPath,
            ExplicitPath = "//depot/game/...",
            StartChange = "100",
            EndChange = "200",
            MaxResults = 500
        });

        Assert.Equal(SearchCost.Fast, plan.Cost);
        Assert.Contains("//depot/game/...@100,@200", plan.Commands[0].Arguments);
    }

    [Fact]
    public void LargeDepotWideDescriptionSearchWithoutStrongBound_IsBlocked()
    {
        var planner = new SearchQueryPlanner();

        SearchQueryPlan plan = planner.Plan(new SearchQuery
        {
            Scope = SearchScope.EntireDepot,
            DescriptionContains = "crash",
            MaxResults = 5000
        });

        Assert.Equal(SearchCost.Blocked, plan.Cost);
        Assert.NotEmpty(plan.Suggestions);
    }

    [Fact]
    public void BoundedDescriptionSearch_IsExpensive()
    {
        var planner = new SearchQueryPlanner();

        SearchQueryPlan plan = planner.Plan(new SearchQuery
        {
            Scope = SearchScope.ExplicitDepotPath,
            ExplicitPath = "//depot/game/...",
            DescriptionContains = "crash",
            MaxResults = 500
        });

        Assert.Equal(SearchCost.Expensive, plan.Cost);
    }

    [Fact]
    public void ChangelistRangeWithChangedFileFilter_PlansBoundedFollowUp()
    {
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            Scope = SearchScope.EntireDepot,
            StartChange = "200",
            EndChange = "100",
            ChangedFileContains = "Engine\\Build.cs",
            MaxResults = 500
        });

        Assert.Equal(SearchCost.Expensive, plan.Cost);
        Assert.Equal("100", plan.Query.StartChange);
        Assert.Equal("200", plan.Query.EndChange);
        Assert.Equal("Engine\\Build.cs", plan.Query.ChangedFileContains);
        Assert.Contains(plan.Reasons, reason => reason.Contains("file metadata", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void LargeDepotWideChangedFileSearchWithoutStrongBound_IsBlocked()
    {
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            Scope = SearchScope.EntireDepot,
            ChangedFileContains = "Build.cs",
            MaxResults = 5000
        });

        Assert.Equal(SearchCost.Blocked, plan.Cost);
    }

    [Theory]
    [InlineData("Build.cs", "//...Build.cs...")]
    [InlineData("Engine\\Renderer", "//...Engine/Renderer...")]
    [InlineData("status@old#1.cs", "//...status%40old%231.cs...")]
    public void ChangedFileFilter_BuildsLiteralEntireDepotSubstringFilespec(string substring, string expected)
    {
        string filespec = SearchQueryPlanner.BuildChangedFileFilespec(new SearchQuery
        {
            Scope = SearchScope.EntireDepot,
            ChangedFileContains = substring
        });

        Assert.Equal(expected, filespec);
    }

    [Fact]
    public void Parser_TreatsPlainTextAsCompleteDescriptionPhrase()
    {
        var parser = new SearchQueryParser();

        SearchQuery query = parser.Parse(new SearchQuery(), "crash on startup");

        Assert.Empty(query.ChangeIds);
        Assert.Equal("crash on startup", query.DescriptionContains);
    }

    [Fact]
    public void Parser_TreatsNumberAsExactChangelist()
    {
        var parser = new SearchQueryParser();

        SearchQuery query = parser.Parse(new SearchQuery(), "12345");

        Assert.Equal(["12345"], query.ChangeIds);
        Assert.Null(query.DescriptionContains);
    }

    [Fact]
    public void FileContainsSearch_BuildsBoundedCaseInsensitiveCommand()
    {
        var planner = new SearchQueryPlanner();

        FileSearchPlan plan = planner.PlanFiles(new FileSearchQuery
        {
            SearchText = "Hero.uasset",
            Scope = SearchScope.EntireDepot,
            MatchMode = FileNameMatchMode.Contains,
            MaxResults = 250,
            IgnoreCase = true
        });

        Assert.Equal(SearchCost.Bounded, plan.Cost);
        Assert.NotNull(plan.Command);
        Assert.Equal("files", plan.Command.Verb);
        Assert.Contains("-i", plan.Command.Arguments);
        Assert.Contains("250", plan.Command.Arguments);
        Assert.Contains("//.../*Hero.uasset*", plan.Command.Arguments);
    }

    [Fact]
    public void FileSearch_DateRangeTakesPrecedenceOverChangeRange()
    {
        var planner = new SearchQueryPlanner();

        FileSearchPlan plan = planner.PlanFiles(new FileSearchQuery
        {
            SearchText = "Material",
            Scope = SearchScope.ExplicitDepotPath,
            ExplicitPath = "//Game/Main/...",
            StartChange = "100",
            EndChange = "200",
            StartDate = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
            EndDate = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero)
        });

        Assert.NotNull(plan.Command);
        string filespec = plan.Command.Arguments[^1];
        Assert.Contains("//Game/Main/.../*Material*", filespec);
        Assert.Contains("@2026/01/02:00:00:00,@2026/01/05:23:59:59", filespec);
        Assert.DoesNotContain("@100", filespec);
    }

    [Fact]
    public void EmptyFileSearch_IsBlockedWithGuidance()
    {
        FileSearchPlan plan = new SearchQueryPlanner().PlanFiles(new FileSearchQuery());

        Assert.True(plan.IsBlocked);
        Assert.NotEmpty(plan.Guidance);
    }
}
