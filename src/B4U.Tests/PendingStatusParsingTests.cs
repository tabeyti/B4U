using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using B4UExtensions = B4U.Extensions.PerforceServiceExtensions;
using B4U.Extensions;
using B4U.Perforce;
using Serilog;

namespace B4U.Tests;

public sealed class PendingStatusParsingTests
{
    [Fact]
    public void ParseUnresolvedChangeIdsFromOutput_FiltersToTargetChanges()
    {
        string output = """
{"change":"12345","depotFile":"//depot/main/a.txt","unresolved":"1"}
{"change":"99999","depotFile":"//depot/main/z.txt","unresolved":"1"}
""";

        HashSet<string> target = new(StringComparer.OrdinalIgnoreCase) { "12345", "23456" };

        HashSet<string> parsed = B4UExtensions.ParseUnresolvedChangeIdsFromOutput(output, target);

        Assert.Contains("12345", parsed);
        Assert.DoesNotContain("99999", parsed);
    }

    [Fact]
    public void ParseUnresolvedChangeIdsFromRecords_FiltersToTargetChanges()
    {
        IReadOnlyList<JsonElement> records =
        [
            CreateElement("""{"change":"12345","depotFile":"//depot/main/a.txt","unresolved":"1"}"""),
            CreateElement("""{"change":"99999","depotFile":"//depot/main/z.txt","unresolved":"1"}""")
        ];

        HashSet<string> target = new(StringComparer.OrdinalIgnoreCase) { "12345", "23456" };

        HashSet<string> parsed = B4UExtensions.ParseUnresolvedChangeIdsFromRecords(records, target);

        Assert.Contains("12345", parsed);
        Assert.DoesNotContain("99999", parsed);
    }

    [Fact]
    public async Task GetPendingChangeStatusBatchAsync_UsesBoundedOpenedProbes()
    {
        var service = new CapturingPerforceService(
            [
                "1001",
                "1003"
            ],
            [
                CreateElement("""{"change":"1002","clientFile":"//ws/b.txt","depotFile":"//depot/b.txt","unresolved":"1"}""")
            ])
        {
            Client = "ws-main"
        };

        Dictionary<string, PendingChangeStatusInfo> statuses = await B4UExtensions.GetPendingChangeStatusBatchAsync(
            service,
            ["1001", "1002", "1003", "1003"]);

        Assert.Equal(3, statuses.Count);
        Assert.True(statuses["1001"].HasOpened);
        Assert.False(statuses["1001"].HasUnresolved);
        Assert.False(statuses["1002"].HasOpened);
        Assert.True(statuses["1002"].HasUnresolved);
        Assert.True(statuses["1003"].HasOpened);
        Assert.DoesNotContain(service.Commands, command => command.Command == "opened");

        List<string[]> openedProbeArgs = service.Commands
            .Where(command => command.Command == "fstat" && command.Args.Contains("-Rco"))
            .Select(command => command.Args)
            .ToList();
        Assert.Equal(3, openedProbeArgs.Count);
        Assert.All(openedProbeArgs, args =>
        {
            Assert.Contains("-m1", args);
            Assert.Contains("-Olhp", args);
            Assert.Contains("-Rco", args);
            Assert.Contains("//ws-main/...", args);
        });
        Assert.Contains(openedProbeArgs, args => ContainsChangeId(args, "1001"));
        Assert.Contains(openedProbeArgs, args => ContainsChangeId(args, "1002"));
        Assert.Contains(openedProbeArgs, args => ContainsChangeId(args, "1003"));

        string[] unresolvedProbeArgs = Assert.Single(
            service.Commands
                .Where(command => command.Command == "fstat" && command.Args.Contains("-Rcu"))
                .Select(command => command.Args));
        Assert.DoesNotContain("-m1", unresolvedProbeArgs);
        Assert.Contains("//ws-main/...", unresolvedProbeArgs);
    }

    [Fact]
    public async Task GetPendingChangeStatusBatchAsync_PropagatesCancellation()
    {
        var service = new CapturingPerforceService([], [])
        {
            Client = "ws-main"
        };
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            B4UExtensions.GetPendingChangeStatusBatchAsync(service, ["1001"], cts.Token));
    }

    private static JsonElement CreateElement(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static bool ContainsChangeId(IReadOnlyList<string> args, string changeId)
    {
        for (int i = 0; i < args.Count - 1; i++)
        {
            if (args[i] == "-e" && args[i + 1] == changeId)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class CapturingPerforceService : PerforceService
    {
        private readonly IReadOnlySet<string> _openedChangeIds;
        private readonly IReadOnlyList<JsonElement> _unresolvedRecords;
        private readonly object _gate = new();

        public CapturingPerforceService(
            IReadOnlyList<string> openedChangeIds,
            IReadOnlyList<JsonElement> unresolvedRecords)
            : base(Log.Logger)
        {
            _openedChangeIds = new HashSet<string>(openedChangeIds, StringComparer.OrdinalIgnoreCase);
            _unresolvedRecords = unresolvedRecords;
        }

        public List<(string Command, string[] Args)> Commands { get; } = [];

        public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(string command, params string[] args)
            => RunRecordsAsync(command, args, CancellationToken.None);

        public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(
            string command,
            IReadOnlyList<string> args,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string[] commandArgs = args.ToArray();

            lock (_gate)
            {
                Commands.Add((command, commandArgs));
            }

            IReadOnlyList<JsonElement> records = command switch
            {
                "fstat" when commandArgs.Contains("-Rco") && TryGetChangeId(commandArgs, out string? changeId) && changeId != null && _openedChangeIds.Contains(changeId) =>
                    [CreateElement($$"""{"change":"{{changeId}}","clientFile":"//ws-main/file.txt","depotFile":"//depot/file.txt","action":"edit"}""")],
                "fstat" when commandArgs.Contains("-Rco") => [],
                "fstat" when commandArgs.Contains("-Rcu") => _unresolvedRecords,
                _ => []
            };

            return Task.FromResult(records);
        }

        private static bool TryGetChangeId(IReadOnlyList<string> args, out string? changeId)
        {
            for (int i = 0; i < args.Count - 1; i++)
            {
                if (args[i] == "-e")
                {
                    changeId = args[i + 1];
                    return true;
                }
            }

            changeId = null;
            return false;
        }
    }
}
