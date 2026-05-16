using System;
using System.Collections.Generic;
using B4U.Models.RevisionGraph;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Produces a simple horizontal lane layout for revision nodes.
/// </summary>
public sealed class RevisionGraphLayoutService : IRevisionGraphLayoutService
{
    private const double OriginX = 48;
    private const double OriginY = 52;
    private const double ColumnWidth = 284;
    private const double RowHeight = 148;

    public IReadOnlyDictionary<RevisionGraphNodeId, RevisionGraphLayoutPosition> ComputeLayout(RevisionGraph graph)
    {
        Dictionary<string, int> laneByDepotFile = new(StringComparer.Ordinal);
        for (int i = 0; i < graph.Lanes.Count; i++)
        {
            laneByDepotFile[graph.Lanes[i].DepotFile] = graph.Lanes[i].Index;
        }

        Dictionary<RevisionGraphNodeId, RevisionGraphLayoutPosition> positions = new(graph.Nodes.Count);
        List<RevisionGraphNode> orderedNodes = new(graph.Nodes);
        orderedNodes.Sort(static (left, right) =>
        {
            int timeCompare = left.SubmittedAt.CompareTo(right.SubmittedAt);
            if (timeCompare != 0)
            {
                return timeCompare;
            }

            return left.Revision.CompareTo(right.Revision);
        });

        for (int i = 0; i < orderedNodes.Count; i++)
        {
            RevisionGraphNode node = orderedNodes[i];
            int row = laneByDepotFile.TryGetValue(node.DepotFile, out int laneIndex) ? laneIndex : 0;
            double x = OriginX + (i * ColumnWidth);
            double y = OriginY + (row * RowHeight) + GetActionBandOffset(node.Kind);
            positions[node.Id] = new RevisionGraphLayoutPosition(x, y);
        }

        return positions;
    }

    private static double GetActionBandOffset(RevisionGraphNodeKind kind)
    {
        return kind switch
        {
            RevisionGraphNodeKind.Branch or RevisionGraphNodeKind.Copy or RevisionGraphNodeKind.MoveAdd => -24,
            RevisionGraphNodeKind.Delete or RevisionGraphNodeKind.MoveDelete or RevisionGraphNodeKind.Undo => 24,
            _ => 0
        };
    }
}
