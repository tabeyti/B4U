using System;
using System.Collections.Generic;

namespace B4U.Models.RevisionGraph;

public enum RevisionGraphHistoryMode
{
    Linear,
    FollowBranches,
    ContentHistory
}

public enum RevisionGraphDirection
{
    AncestorsAndDescendants,
    AncestorsOnly,
    DescendantsOnly
}

public enum RevisionGraphNodeKind
{
    Add,
    Edit,
    Delete,
    Branch,
    Merge,
    Copy,
    MoveAdd,
    MoveDelete,
    Import,
    Undo,
    Unknown
}

public enum RevisionGraphEdgeKind
{
    RevisionNext,
    BranchFrom,
    BranchInto,
    MergeFrom,
    MergeInto,
    CopyFrom,
    CopyInto,
    Ignored,
    DeleteFrom,
    DeleteInto,
    Undo,
    UndoneBy,
    Rename,
    Unknown
}

public readonly record struct RevisionGraphNodeId(string DepotFile, long Revision);
public readonly record struct RevisionGraphLayoutPosition(double X, double Y);

public sealed record RevisionGraphRequest(
    string DepotFile,
    int MaxRevisions,
    RevisionGraphHistoryMode HistoryMode,
    RevisionGraphDirection Direction,
    IReadOnlyList<string> IncludePathFilters,
    IReadOnlyList<string> ExcludePathFilters);

public sealed record RevisionGraphLane(
    string DepotFile,
    int Index);

public sealed record RevisionGraphNode(
    RevisionGraphNodeId Id,
    string DepotFile,
    long Revision,
    long Change,
    string Action,
    DateTimeOffset SubmittedAt,
    string User,
    string FileType,
    string Description,
    RevisionGraphNodeKind Kind);

public sealed record RevisionGraphEdge(
    RevisionGraphNodeId SourceId,
    RevisionGraphNodeId TargetId,
    RevisionGraphEdgeKind Kind,
    string How,
    string? Change,
    bool IsContentFlow,
    bool IsUndoFlow);

public sealed record RevisionGraphSummary(
    int NodeCount,
    int EdgeCount,
    int LaneCount,
    bool IsTruncated);

public sealed record RevisionGraph(
    IReadOnlyList<RevisionGraphLane> Lanes,
    IReadOnlyList<RevisionGraphNode> Nodes,
    IReadOnlyList<RevisionGraphEdge> Edges,
    RevisionGraphNodeId? FocusNodeId,
    RevisionGraphSummary Summary);
