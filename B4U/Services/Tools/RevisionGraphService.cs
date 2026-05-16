using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models.RevisionGraph;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Tools;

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
        HashSet<RevisionGraphNodeId> existingNodeIds = new(nodes.Count);
        foreach (RevisionGraphNode node in nodes)
        {
            existingNodeIds.Add(node.Id);
        }

        List<RevisionGraphLane> lanes = [new RevisionGraphLane(fileLog.DepotFile, 0)];

        IReadOnlyList<IntegratedRecord> integratedRecords = await _perforceService.IntegratedAsync(request.DepotFile, cancellationToken).ConfigureAwait(false);
        AppendIntegrationProjection(nodes, edges, lanes, existingNodeIds, integratedRecords);

        RevisionGraphNodeId? focusNodeId = nodes.Count > 0 ? nodes[0].Id : null;
        bool isTruncated = nodes.Count >= maxRevisions;
        return new RevisionGraph(
            lanes,
            nodes,
            edges,
            focusNodeId,
            new RevisionGraphSummary(nodes.Count, edges.Count, lanes.Count, isTruncated));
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

    private static void AppendIntegrationProjection(
        List<RevisionGraphNode> nodes,
        List<RevisionGraphEdge> edges,
        List<RevisionGraphLane> lanes,
        HashSet<RevisionGraphNodeId> existingNodeIds,
        IReadOnlyList<IntegratedRecord> integratedRecords)
    {
        if (integratedRecords.Count == 0)
        {
            return;
        }

        Dictionary<string, int> laneByDepotFile = new(StringComparer.Ordinal);
        for (int i = 0; i < lanes.Count; i++)
        {
            laneByDepotFile[lanes[i].DepotFile] = lanes[i].Index;
        }

        for (int i = 0; i < integratedRecords.Count; i++)
        {
            IntegratedRecord record = integratedRecords[i];
            if (!RevisionGraphIntegrationNormalizer.TryParseRepresentativeRevision(record.FromRev, out long fromRevision))
            {
                continue;
            }

            if (!RevisionGraphIntegrationNormalizer.TryParseRepresentativeRevision(record.ToRev, out long toRevision))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(record.FromFile) || string.IsNullOrWhiteSpace(record.ToFile))
            {
                continue;
            }

            var sourceId = new RevisionGraphNodeId(record.FromFile, fromRevision);
            var targetId = new RevisionGraphNodeId(record.ToFile, toRevision);

            EnsurePlaceholderNode(nodes, existingNodeIds, sourceId, record.How);
            EnsurePlaceholderNode(nodes, existingNodeIds, targetId, record.How);
            EnsureLane(lanes, laneByDepotFile, record.FromFile);
            EnsureLane(lanes, laneByDepotFile, record.ToFile);

            RevisionGraphEdgeKind edgeKind = RevisionGraphIntegrationNormalizer.ToEdgeKind(record.How);
            edges.Add(new RevisionGraphEdge(
                sourceId,
                targetId,
                edgeKind,
                record.How,
                string.IsNullOrWhiteSpace(record.Change) ? null : record.Change,
                false,
                edgeKind is RevisionGraphEdgeKind.Undo or RevisionGraphEdgeKind.UndoneBy));
        }
    }

    private static void EnsurePlaceholderNode(
        List<RevisionGraphNode> nodes,
        HashSet<RevisionGraphNodeId> existingNodeIds,
        RevisionGraphNodeId nodeId,
        string how)
    {
        if (existingNodeIds.Contains(nodeId))
        {
            return;
        }

        var node = new RevisionGraphNode(
            nodeId,
            nodeId.DepotFile,
            nodeId.Revision,
            0,
            how,
            DateTimeOffset.UnixEpoch,
            string.Empty,
            string.Empty,
            string.Empty,
            RevisionGraphNodeKind.Unknown);
        nodes.Add(node);
        existingNodeIds.Add(nodeId);
    }

    private static void EnsureLane(List<RevisionGraphLane> lanes, Dictionary<string, int> laneByDepotFile, string depotFile)
    {
        if (laneByDepotFile.ContainsKey(depotFile))
        {
            return;
        }

        int nextIndex = lanes.Count;
        lanes.Add(new RevisionGraphLane(depotFile, nextIndex));
        laneByDepotFile[depotFile] = nextIndex;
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
