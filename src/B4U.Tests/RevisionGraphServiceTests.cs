using B4U.Models.RevisionGraph;
using B4U.Perforce;
using B4U.Services.Tools;
using Serilog;

namespace B4U.Tests;

public sealed class RevisionGraphServiceTests
{
    [Fact]
    public async Task LoadAsync_ProjectsBranchFromRecordsFromFileLogIntegrationFields()
    {
        var perforce = new RevisionGraphPerforceServiceStub();
        var sut = new RevisionGraphService(new LoggerConfiguration().CreateLogger(), perforce);
        var request = new RevisionGraphRequest(
            "//depot/main/file.cpp",
            200,
            RevisionGraphHistoryMode.FollowBranches,
            RevisionGraphDirection.AncestorsOnly,
            [],
            []);

        RevisionGraph graph = await sut.LoadAsync(request);

        var relatedNodeId = new RevisionGraphNodeId("//depot/release/file.cpp", 3);
        Assert.Contains(graph.Nodes, node => node.Id == relatedNodeId);
        Assert.Contains(
            graph.Edges,
            edge => edge.SourceId == relatedNodeId
                && edge.TargetId == new RevisionGraphNodeId("//depot/main/file.cpp", 5)
                && edge.Kind == RevisionGraphEdgeKind.BranchFrom);
        Assert.DoesNotContain(perforce.Commands, command => command.StartsWith("integrated ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LoadAsync_ProjectsBranchIntoRecordsFromRealTaggedFileLogOutput()
    {
        var perforce = new RevisionGraphPerforceServiceStub();
        var sut = new RevisionGraphService(new LoggerConfiguration().CreateLogger(), perforce);
        var request = new RevisionGraphRequest(
            "//depot/project/main/TraversalPolicy.cs",
            200,
            RevisionGraphHistoryMode.FollowBranches,
            RevisionGraphDirection.AncestorsAndDescendants,
            [],
            []);

        RevisionGraph graph = await sut.LoadAsync(request);

        var mainRevision = new RevisionGraphNodeId("//depot/project/main/TraversalPolicy.cs", 2);
        var devRevision = new RevisionGraphNodeId("//depot/project/dev/TraversalPolicy.cs", 1);
        Assert.Contains(graph.Nodes, node => node.Id == mainRevision);
        RevisionGraphNode devNode = Assert.Single(graph.Nodes, node => node.Id == devRevision);
        Assert.Equal(1019, devNode.Change);
        Assert.Contains(
            graph.Edges,
            edge => edge.SourceId == mainRevision
                && edge.TargetId == devRevision
                && edge.Kind == RevisionGraphEdgeKind.BranchInto);
        Assert.Contains(
            perforce.Commands,
            command => command == "filelog -l -t -m1 //depot/project/dev/TraversalPolicy.cs#1");
        Assert.DoesNotContain(perforce.Commands, command => command.StartsWith("integrated ", StringComparison.Ordinal));
    }

    private sealed class RevisionGraphPerforceServiceStub : PerforceService
    {
        public RevisionGraphPerforceServiceStub()
            : base(new LoggerConfiguration().CreateLogger())
        {
        }

        public List<string> Commands { get; } = [];

        private static System.Text.Json.JsonElement ParseElement(string json)
        {
            using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            Commands.Add($"{command} {string.Join(' ', args)}");
            string path = args.Length == 0 ? string.Empty : args[^1];
            if (command == "filelog" && path == "//depot/main/file.cpp")
            {
                return Task.FromResult<string?>(
                    """
                    {"depotFile":"//depot/main/file.cpp","rev0":"5","action0":"edit","change0":"500","time0":"2000","user0":"main_user","desc0":"main edit","type0":"text","file0,0":"//depot/release/file.cpp","how0,0":"branch from","srev0,0":"#none","erev0,0":"#3"}
                    """);
            }

            if (command == "filelog" && path == "//depot/project/main/TraversalPolicy.cs")
            {
                return Task.FromResult<string?>(
                    """
                    {"depotFile":"//depot/project/main/TraversalPolicy.cs","rev0":"2","action0":"edit","change0":"1016","time0":"2000","user0":"main_user","desc0":"main edit","type0":"text","rev1":"1","action1":"add","change1":"1015","time1":"1900","user1":"main_user","desc1":"main add","type1":"text","file0,0":"//depot/project/dev/TraversalPolicy.cs","how0,0":"branch into","srev0,0":"#none","erev0,0":"#1"}
                    """);
            }

            if (command == "filelog" && path == "//depot/release/file.cpp#3")
            {
                return Task.FromResult<string?>(
                    """
                    {"depotFile":"//depot/release/file.cpp","rev0":"3","action0":"branch","change0":"300","time0":"1500","user0":"rel_user","desc0":"release branch","type0":"text"}
                    """);
            }

            if (command == "filelog" && path == "//depot/project/dev/TraversalPolicy.cs#1")
            {
                return Task.FromResult<string?>(
                    """
                    {"depotFile":"//depot/project/dev/TraversalPolicy.cs","rev0":"1","action0":"branch","change0":"1019","time0":"1950","user0":"dev_user","desc0":"dev branch","type0":"text"}
                    """);
            }

            if (command == "integrated" && path == "//depot/project/main/TraversalPolicy.cs")
            {
                throw new InvalidOperationException("Revision graph should use filelog integration fields instead of p4 integrated.");
            }

            if (command == "integrated" && path == "//depot/main/file.cpp")
            {
                throw new InvalidOperationException("Revision graph should use filelog integration fields instead of p4 integrated.");
            }

            return Task.FromResult<string?>(null);
        }

        public override Task<IReadOnlyList<System.Text.Json.JsonElement>> RunRecordsAsync(string command, params string[] args)
        {
            Commands.Add($"{command} {string.Join(' ', args)}");
            string path = args.Length == 0 ? string.Empty : args[^1];
            if (command == "filelog" && path == "//depot/main/file.cpp")
            {
                return Task.FromResult<IReadOnlyList<System.Text.Json.JsonElement>>(
                    [ParseElement("""
                    {"depotFile":"//depot/main/file.cpp","rev0":"5","action0":"edit","change0":"500","time0":"2000","user0":"main_user","desc0":"main edit","type0":"text","file0,0":"//depot/release/file.cpp","how0,0":"branch from","srev0,0":"#none","erev0,0":"#3"}
                    """)]);
            }

            if (command == "filelog" && path == "//depot/project/main/TraversalPolicy.cs")
            {
                return Task.FromResult<IReadOnlyList<System.Text.Json.JsonElement>>(
                    [ParseElement("""
                    {"depotFile":"//depot/project/main/TraversalPolicy.cs","rev0":"2","action0":"edit","change0":"1016","time0":"2000","user0":"main_user","desc0":"main edit","type0":"text","rev1":"1","action1":"add","change1":"1015","time1":"1900","user1":"main_user","desc1":"main add","type1":"text","file0,0":"//depot/project/dev/TraversalPolicy.cs","how0,0":"branch into","srev0,0":"#none","erev0,0":"#1"}
                    """)]);
            }

            if (command == "filelog" && path == "//depot/release/file.cpp#3")
            {
                return Task.FromResult<IReadOnlyList<System.Text.Json.JsonElement>>(
                    [ParseElement("""
                    {"depotFile":"//depot/release/file.cpp","rev0":"3","action0":"branch","change0":"300","time0":"1500","user0":"rel_user","desc0":"release branch","type0":"text"}
                    """)]);
            }

            if (command == "filelog" && path == "//depot/project/dev/TraversalPolicy.cs#1")
            {
                return Task.FromResult<IReadOnlyList<System.Text.Json.JsonElement>>(
                    [ParseElement("""
                    {"depotFile":"//depot/project/dev/TraversalPolicy.cs","rev0":"1","action0":"branch","change0":"1019","time0":"1950","user0":"dev_user","desc0":"dev branch","type0":"text"}
                    """)]);
            }

            return Task.FromResult<IReadOnlyList<System.Text.Json.JsonElement>>([]);
        }
    }
}
