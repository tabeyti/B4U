using B4U.Models.RevisionGraph;
using B4U.Perforce;
using B4U.Services.Tools;
using Serilog;

namespace B4U.Tests;

public sealed class RevisionGraphServiceTests
{
    [Fact]
    public async Task LoadAsync_HydratesMissingIntegrationEndpointRevisionMetadata()
    {
        var perforce = new RevisionGraphPerforceServiceStub();
        var sut = new RevisionGraphService(new LoggerConfiguration().CreateLogger(), perforce);
        var request = new RevisionGraphRequest(
            "//depot/main/file.cpp",
            200,
            RevisionGraphHistoryMode.Linear,
            RevisionGraphDirection.AncestorsOnly,
            [],
            []);

        RevisionGraph graph = await sut.LoadAsync(request);

        RevisionGraphNode relatedNode = Assert.Single(
            graph.Nodes,
            node => node.DepotFile == "//depot/release/file.cpp" && node.Revision == 3);
        Assert.Equal(300, relatedNode.Change);
        Assert.Equal("branch", relatedNode.Action);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1500), relatedNode.SubmittedAt);
        Assert.Contains(
            graph.Edges,
            edge => edge.SourceId == relatedNode.Id
                && edge.TargetId == new RevisionGraphNodeId("//depot/main/file.cpp", 5)
                && edge.Kind == RevisionGraphEdgeKind.BranchFrom);
        Assert.Contains(
            perforce.Commands,
            command => command == "filelog -l -t -m1 //depot/release/file.cpp#3");
    }

    private sealed class RevisionGraphPerforceServiceStub : PerforceService
    {
        public RevisionGraphPerforceServiceStub()
            : base(new LoggerConfiguration().CreateLogger())
        {
        }

        public List<string> Commands { get; } = [];

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            Commands.Add($"{command} {string.Join(' ', args)}");
            string path = args.Length == 0 ? string.Empty : args[^1];
            if (command == "filelog" && path == "//depot/main/file.cpp")
            {
                return Task.FromResult<string?>(
                    """
                    {"depotFile":"//depot/main/file.cpp","rev0":"5","action0":"edit","change0":"500","time0":"2000","user0":"main_user","desc0":"main edit","type0":"text"}
                    """);
            }

            if (command == "filelog" && path == "//depot/release/file.cpp#3")
            {
                return Task.FromResult<string?>(
                    """
                    {"depotFile":"//depot/release/file.cpp","rev0":"3","action0":"branch","change0":"300","time0":"1500","user0":"rel_user","desc0":"release branch","type0":"text"}
                    """);
            }

            if (command == "integrated" && path == "//depot/main/file.cpp")
            {
                return Task.FromResult<string?>(
                    """
                    {"fromFile":"//depot/release/file.cpp","fromRev":"#3","toFile":"//depot/main/file.cpp","toRev":"#5","how":"branch from","change":"500"}
                    """);
            }

            return Task.FromResult<string?>(null);
        }
    }
}
