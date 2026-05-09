using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models.RevisionGraph;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Builds a bounded, single-file revision graph from filelog data.
/// </summary>
public sealed class RevisionGraphService : IRevisionGraphService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;

    public RevisionGraphService(
        ILogger logger,
        PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }

    public async Task<RevisionGraph> LoadAsync(RevisionGraphRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.DepotFile))
        {
            return EmptyGraph();
        }

        int maxRevisions = Math.Clamp(request.MaxRevisions, 1, 5000);
        FileLogRecord? fileLog = await _perforceService.FileLogAsync(request.DepotFile, maxRevisions, cancellationToken).ConfigureAwait(false);
        if (fileLog == null)
        {
            return EmptyGraph();
        }

        List<RevisionGraphNode> nodes = BuildNodes(fileLog);
        List<RevisionGraphEdge> edges = BuildRevisionEdges(nodes);

        RevisionGraphNodeId? focusNodeId = nodes.Count > 0 ? nodes[0].Id : null;
        bool isTruncated = nodes.Count >= maxRevisions;
        return new RevisionGraph(
            [new RevisionGraphLane(fileLog.DepotFile, 0)],
            nodes,
            edges,
            focusNodeId,
            new RevisionGraphSummary(nodes.Count, edges.Count, 1, isTruncated));
    }

    private List<RevisionGraphNode> BuildNodes(FileLogRecord fileLog)
    {
        int count = MinCount(
            fileLog.Revisions.Count,
            fileLog.Actions.Count,
            fileLog.Changes.Count,
            fileLog.Times.Count,
            fileLog.Users.Count,
            fileLog.Descriptions.Count);

        List<RevisionGraphNode> nodes = new(count);
        for (int i = 0; i < count; i++)
        {
            long revision = fileLog.Revisions[i];
            long change = fileLog.Changes[i];
            long unixTime = fileLog.Times[i];
            string action = fileLog.Actions[i];
            string user = fileLog.Users[i];
            string description = fileLog.Descriptions[i];
            string fileType = i < fileLog.FileTypes.Count ? fileLog.FileTypes[i] : string.Empty;
            DateTimeOffset submittedAt;
            try
            {
                submittedAt = DateTimeOffset.FromUnixTimeSeconds(unixTime);
            }
            catch (ArgumentOutOfRangeException)
            {
                _logger.Warning("Invalid filelog time {Time} for {DepotFile}#{Revision}", unixTime, fileLog.DepotFile, revision);
                submittedAt = DateTimeOffset.UnixEpoch;
            }

            nodes.Add(new RevisionGraphNode(
                new RevisionGraphNodeId(fileLog.DepotFile, revision),
                fileLog.DepotFile,
                revision,
                change,
                action,
                submittedAt,
                user,
                fileType,
                description,
                ToNodeKind(action)));
        }

        return nodes;
    }

    private static List<RevisionGraphEdge> BuildRevisionEdges(IReadOnlyList<RevisionGraphNode> nodes)
    {
        if (nodes.Count < 2)
        {
            return [];
        }

        List<RevisionGraphEdge> edges = new(nodes.Count - 1);
        for (int i = 0; i < nodes.Count - 1; i++)
        {
            RevisionGraphNode source = nodes[i + 1];
            RevisionGraphNode target = nodes[i];
            edges.Add(new RevisionGraphEdge(
                source.Id,
                target.Id,
                RevisionGraphEdgeKind.RevisionNext,
                "revision-next",
                source.Change.ToString(),
                false,
                false));
        }

        return edges;
    }

    private static RevisionGraphNodeKind ToNodeKind(string action)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            return RevisionGraphNodeKind.Unknown;
        }

        return action.Trim().ToLowerInvariant() switch
        {
            "add" => RevisionGraphNodeKind.Add,
            "edit" => RevisionGraphNodeKind.Edit,
            "delete" => RevisionGraphNodeKind.Delete,
            "branch" => RevisionGraphNodeKind.Branch,
            "merge" => RevisionGraphNodeKind.Merge,
            "copy" => RevisionGraphNodeKind.Copy,
            "move/add" => RevisionGraphNodeKind.MoveAdd,
            "move/delete" => RevisionGraphNodeKind.MoveDelete,
            "import" => RevisionGraphNodeKind.Import,
            "undo" => RevisionGraphNodeKind.Undo,
            _ => RevisionGraphNodeKind.Unknown
        };
    }

    private static int MinCount(params int[] values)
    {
        if (values.Length == 0)
        {
            return 0;
        }

        int min = values[0];
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] < min)
            {
                min = values[i];
            }
        }

        return min;
    }

    private static RevisionGraph EmptyGraph()
    {
        return new RevisionGraph(
            [],
            [],
            [],
            null,
            new RevisionGraphSummary(0, 0, 0, false));
    }
}
