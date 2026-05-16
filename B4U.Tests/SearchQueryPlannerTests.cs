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
    public void DepotWideDescriptionSearchWithoutStrongBound_IsBlocked()
    {
        var planner = new SearchQueryPlanner();

        SearchQueryPlan plan = planner.Plan(new SearchQuery
        {
            Scope = SearchScope.EntireDepot,
            DescriptionContains = "crash",
            MaxResults = 500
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
    public void Parser_ExtractsCommonTokens()
    {
        var parser = new SearchQueryParser();

        SearchQuery query = parser.Parse(new SearchQuery(), "123-200 user:alice client:main_ws desc:crash");

        Assert.Equal("123", query.StartChange);
        Assert.Equal("200", query.EndChange);
        Assert.Equal("alice", query.User);
        Assert.Equal("main_ws", query.Client);
        Assert.Equal("crash", query.DescriptionContains);
    }
}
