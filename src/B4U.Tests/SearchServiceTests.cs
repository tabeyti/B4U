using System.Text.Json;
using B4U.Models.Search;
using B4U.Perforce;
using B4U.Services.Tools;
using Serilog;

namespace B4U.Tests;

public sealed class SearchServiceTests
{
    [Fact]
    public async Task ChangedFileFilter_ReturnsOnlyCandidatesWithMatchingDepotPaths()
    {
        var perforceService = new ChangedFileSearchPerforceService();
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            Scope = SearchScope.EntireDepot,
            StartChange = "100",
            EndChange = "101",
            ChangedFileContains = "Engine\\Build.cs",
            MaxResults = 50
        });

        IReadOnlyList<ChangeSearchResult> results = await new SearchService(perforceService)
            .SearchChangesAsync(plan, allowExpensive: true, TestContext.Current.CancellationToken);

        ChangeSearchResult result = Assert.Single(results);
        Assert.Equal("101", result.Change);
        Assert.Equal(["//depot/Main/Engine/Build.cs"], result.MatchingFiles);
        Assert.Equal("Changed-file match", result.MatchSummary);
        Assert.Equal("files", perforceService.RecordsCommand);
        Assert.Equal(
            ["-i", "//...Engine/Build.cs...@=101", "//...Engine/Build.cs...@=100"],
            perforceService.RecordsArguments);
    }

    private sealed class ChangedFileSearchPerforceService : PerforceService
    {
        public ChangedFileSearchPerforceService()
            : base(Log.Logger)
        {
        }

        public string RecordsCommand { get; private set; } = string.Empty;

        public IReadOnlyList<string> RecordsArguments { get; private set; } = [];

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            Assert.Equal("changes", command);
            return Task.FromResult<string?>(
                "{\"change\":\"101\",\"user\":\"alice\",\"time\":\"1\",\"client\":\"main\",\"desc\":\"matching change\"}\n" +
                "{\"change\":\"100\",\"user\":\"bob\",\"time\":\"1\",\"client\":\"main\",\"desc\":\"other change\"}");
        }

        public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(
            string command,
            IReadOnlyList<string> args,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RecordsCommand = command;
            RecordsArguments = args.ToArray();
            return Task.FromResult<IReadOnlyList<JsonElement>>(
            [
                CreateElement("{\"change\":\"101\",\"depotFile\":\"//depot/Main/Engine/Build.cs\",\"rev\":\"2\",\"action\":\"edit\",\"type\":\"text\"}")
            ]);
        }

        private static JsonElement CreateElement(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
    }
}
