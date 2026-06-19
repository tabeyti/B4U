using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models.RevisionGraph;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Tools;

/// <summary>
/// Builds a bounded revision graph from filelog and integrated data.
/// </summary>
public sealed class RevisionGraphService : IRevisionGraphService
{
    private const int MaxRelatedStreamCandidates = 96;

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
        var fileLogOptions = new PerforceFileLogQueryOptions(
            maxRevisions,
            IncludeLongDescriptions: true,
            IncludeFileTypes: true,
            FollowBranches: request.HistoryMode is RevisionGraphHistoryMode.FollowBranches or RevisionGraphHistoryMode.ContentHistory,
            ContentHistory: request.HistoryMode == RevisionGraphHistoryMode.ContentHistory);

        IReadOnlyList<FileLogRecord> fileLogs = await _perforceService
            .FileLogAsync(request.DepotFile, fileLogOptions, cancellationToken)
            .ConfigureAwait(false);
        if (fileLogs.Count == 0)
        {
            return EmptyGraph();
        }

        List<FileLogRecord> filteredFileLogs = ApplyPathFilters(fileLogs, request.IncludePathFilters, request.ExcludePathFilters);
        if (request.HistoryMode is RevisionGraphHistoryMode.FollowBranches or RevisionGraphHistoryMode.ContentHistory)
        {
            IReadOnlyList<FileLogRecord> relatedStreamFileLogs = await LoadRelatedStreamFileHeadsAsync(
                request.DepotFile,
                request.IncludePathFilters,
                request.ExcludePathFilters,
                cancellationToken).ConfigureAwait(false);
            AppendMissingFileLogs(filteredFileLogs, relatedStreamFileLogs);
        }

        if (filteredFileLogs.Count == 0)
        {
            return EmptyGraph();
        }

        IReadOnlyList<IntegratedRecord> integratedRecords = await LoadIntegratedRecordsAsync(
            request.DepotFile,
            request.Direction,
            cancellationToken).ConfigureAwait(false);
        integratedRecords = FilterIntegratedRecordsForDirection(integratedRecords, request.DepotFile, request.Direction);

        if (integratedRecords.Count > 0)
        {
            IReadOnlyList<FileLogRecord> endpointFileLogs = await LoadMissingIntegrationEndpointFileLogsAsync(
                filteredFileLogs,
                integratedRecords,
                request.IncludePathFilters,
                request.ExcludePathFilters,
                cancellationToken).ConfigureAwait(false);
            AppendMissingRevisionFileLogs(filteredFileLogs, endpointFileLogs);
        }

        List<RevisionGraphLane> lanes = BuildLanes(filteredFileLogs, request.DepotFile);
        List<RevisionGraphNode> nodes = BuildNodes(filteredFileLogs);
        List<RevisionGraphEdge> edges = BuildRevisionEdges(nodes);
        HashSet<RevisionGraphNodeId> existingNodeIds = new(nodes.Count);
        foreach (RevisionGraphNode node in nodes)
        {
            existingNodeIds.Add(node.Id);
        }

        AppendIntegrationProjection(nodes, edges, lanes, existingNodeIds, integratedRecords);

        RevisionGraphNodeId? focusNodeId = ResolveFocusNodeId(nodes, request.DepotFile);
        bool isTruncated = nodes.Count >= maxRevisions;
        return new RevisionGraph(
            lanes,
            nodes,
            edges,
            focusNodeId,
            new RevisionGraphSummary(nodes.Count, edges.Count, lanes.Count, isTruncated));
    }

    private List<RevisionGraphNode> BuildNodes(IReadOnlyList<FileLogRecord> fileLogs)
    {
        int capacity = 0;
        for (int i = 0; i < fileLogs.Count; i++)
        {
            capacity += fileLogs[i].Revisions.Count;
        }

        List<RevisionGraphNode> nodes = new(Math.Max(capacity, 4));
        for (int fileIndex = 0; fileIndex < fileLogs.Count; fileIndex++)
        {
            FileLogRecord fileLog = fileLogs[fileIndex];
            int count = MinCount(
                fileLog.Revisions.Count,
                fileLog.Actions.Count,
                fileLog.Changes.Count,
                fileLog.Times.Count,
                fileLog.Users.Count,
                fileLog.Descriptions.Count);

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
        }

        return nodes;
    }

    private static List<RevisionGraphEdge> BuildRevisionEdges(IReadOnlyList<RevisionGraphNode> nodes)
    {
        if (nodes.Count < 2)
        {
            return [];
        }

        Dictionary<string, List<RevisionGraphNode>> nodesByDepotFile = new(StringComparer.Ordinal);
        for (int i = 0; i < nodes.Count; i++)
        {
            RevisionGraphNode node = nodes[i];
            if (!nodesByDepotFile.TryGetValue(node.DepotFile, out List<RevisionGraphNode>? bucket))
            {
                bucket = [];
                nodesByDepotFile[node.DepotFile] = bucket;
            }

            bucket.Add(node);
        }

        List<RevisionGraphEdge> edges = [];
        foreach ((string _, List<RevisionGraphNode> fileNodes) in nodesByDepotFile)
        {
            fileNodes.Sort(static (left, right) => right.Revision.CompareTo(left.Revision));
            for (int i = 0; i < fileNodes.Count - 1; i++)
            {
                RevisionGraphNode source = fileNodes[i + 1];
                RevisionGraphNode target = fileNodes[i];
                edges.Add(new RevisionGraphEdge(
                    source.Id,
                    target.Id,
                    RevisionGraphEdgeKind.RevisionNext,
                    "revision-next",
                    source.Change.ToString(),
                    false,
                    false));
            }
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

            long change = TryParsePositiveLong(record.Change, out long parsedChange) ? parsedChange : 0;
            EnsurePlaceholderNode(nodes, existingNodeIds, sourceId, record.How, change);
            EnsurePlaceholderNode(nodes, existingNodeIds, targetId, record.How, change);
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
        string how,
        long change)
    {
        if (existingNodeIds.Contains(nodeId))
        {
            return;
        }

        var node = new RevisionGraphNode(
            nodeId,
            nodeId.DepotFile,
            nodeId.Revision,
            change,
            how,
            DateTimeOffset.UnixEpoch,
            string.Empty,
            string.Empty,
            string.Empty,
            RevisionGraphNodeKind.Unknown);
        nodes.Add(node);
        existingNodeIds.Add(nodeId);
    }

    private async Task<IReadOnlyList<IntegratedRecord>> LoadIntegratedRecordsAsync(
        string depotFile,
        RevisionGraphDirection direction,
        CancellationToken cancellationToken)
    {
        if (direction == RevisionGraphDirection.DescendantsOnly)
        {
            return await _perforceService
                .IntegratedAsync(depotFile, new PerforceIntegratedQueryOptions(IntoOnly: true, MaxResults: 0), cancellationToken)
                .ConfigureAwait(false);
        }

        IReadOnlyList<IntegratedRecord> regularRecords = await _perforceService
            .IntegratedAsync(depotFile, new PerforceIntegratedQueryOptions(IntoOnly: false, MaxResults: 0), cancellationToken)
            .ConfigureAwait(false);
        if (direction == RevisionGraphDirection.AncestorsOnly)
        {
            return regularRecords;
        }

        IReadOnlyList<IntegratedRecord> intoOnlyRecords = await _perforceService
            .IntegratedAsync(depotFile, new PerforceIntegratedQueryOptions(IntoOnly: true, MaxResults: 0), cancellationToken)
            .ConfigureAwait(false);
        return MergeIntegratedRecords(regularRecords, intoOnlyRecords);
    }

    private async Task<IReadOnlyList<FileLogRecord>> LoadMissingIntegrationEndpointFileLogsAsync(
        IReadOnlyList<FileLogRecord> currentFileLogs,
        IReadOnlyList<IntegratedRecord> integratedRecords,
        IReadOnlyList<string> includePathFilters,
        IReadOnlyList<string> excludePathFilters,
        CancellationToken cancellationToken)
    {
        HashSet<RevisionGraphNodeId> loadedRevisionIds = BuildRevisionIdSet(currentFileLogs);
        HashSet<RevisionGraphNodeId> requestedRevisionIds = [];
        List<RevisionGraphNodeId> missingRevisionIds = [];
        for (int i = 0; i < integratedRecords.Count; i++)
        {
            IntegratedRecord record = integratedRecords[i];
            AddMissingIntegrationEndpoint(record.FromFile, record.FromRev);
            AddMissingIntegrationEndpoint(record.ToFile, record.ToRev);
        }

        if (missingRevisionIds.Count == 0)
        {
            return [];
        }

        List<FileLogRecord> fileLogs = [];
        var options = new PerforceFileLogQueryOptions(
            MaxRevisions: 1,
            IncludeLongDescriptions: true,
            IncludeFileTypes: true);
        for (int i = 0; i < missingRevisionIds.Count; i++)
        {
            RevisionGraphNodeId id = missingRevisionIds[i];
            IReadOnlyList<FileLogRecord> endpointLogs = await _perforceService.FileLogAsync(
                $"{id.DepotFile}#{id.Revision}",
                options,
                cancellationToken).ConfigureAwait(false);
            AppendMissingRevisionFileLogs(fileLogs, ApplyPathFilters(endpointLogs, includePathFilters, excludePathFilters));
        }

        return fileLogs;

        void AddMissingIntegrationEndpoint(string depotFile, string rawRevision)
        {
            if (string.IsNullOrWhiteSpace(depotFile)
                || !RevisionGraphIntegrationNormalizer.TryParseRepresentativeRevision(rawRevision, out long revision))
            {
                return;
            }

            var id = new RevisionGraphNodeId(depotFile, revision);
            if (!loadedRevisionIds.Contains(id) && requestedRevisionIds.Add(id))
            {
                missingRevisionIds.Add(id);
            }
        }
    }

    private static IReadOnlyList<IntegratedRecord> MergeIntegratedRecords(
        IReadOnlyList<IntegratedRecord> first,
        IReadOnlyList<IntegratedRecord> second)
    {
        if (first.Count == 0)
        {
            return second;
        }

        if (second.Count == 0)
        {
            return first;
        }

        List<IntegratedRecord> merged = new(first.Count + second.Count);
        HashSet<string> seen = new(StringComparer.Ordinal);
        AddIntegratedRecords(merged, seen, first);
        AddIntegratedRecords(merged, seen, second);
        return merged;
    }

    private static void AddIntegratedRecords(
        List<IntegratedRecord> destination,
        HashSet<string> seen,
        IReadOnlyList<IntegratedRecord> source)
    {
        for (int i = 0; i < source.Count; i++)
        {
            IntegratedRecord record = source[i];
            string key = string.Join('\u001f', record.FromFile, record.FromRev, record.ToFile, record.ToRev, record.How, record.Change);
            if (seen.Add(key))
            {
                destination.Add(record);
            }
        }
    }

    private static bool TryParsePositiveLong(string value, out long parsed)
    {
        return long.TryParse(value, out parsed) && parsed > 0;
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

    private static List<FileLogRecord> ApplyPathFilters(
        IReadOnlyList<FileLogRecord> fileLogs,
        IReadOnlyList<string> includeFilters,
        IReadOnlyList<string> excludeFilters)
    {
        List<string> includes = NormalizePathFilters(includeFilters);
        List<string> excludes = NormalizePathFilters(excludeFilters);
        if (includes.Count == 0 && excludes.Count == 0)
        {
            return [.. fileLogs];
        }

        List<FileLogRecord> filtered = [];
        for (int i = 0; i < fileLogs.Count; i++)
        {
            FileLogRecord log = fileLogs[i];
            string depotFile = log.DepotFile;
            bool includeMatch = includes.Count == 0 || MatchesAnyFilter(depotFile, includes);
            bool excludeMatch = excludes.Count > 0 && MatchesAnyFilter(depotFile, excludes);
            if (includeMatch && !excludeMatch)
            {
                filtered.Add(log);
            }
        }

        return filtered;
    }

    private static List<RevisionGraphLane> BuildLanes(IReadOnlyList<FileLogRecord> fileLogs, string focusDepotFile)
    {
        var uniquePaths = new List<string>(fileLogs.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(focusDepotFile))
        {
            uniquePaths.Add(focusDepotFile);
            seen.Add(focusDepotFile);
        }

        for (int i = 0; i < fileLogs.Count; i++)
        {
            string depotFile = fileLogs[i].DepotFile;
            if (seen.Add(depotFile))
            {
                uniquePaths.Add(depotFile);
            }
        }

        List<RevisionGraphLane> lanes = new(uniquePaths.Count);
        for (int i = 0; i < uniquePaths.Count; i++)
        {
            lanes.Add(new RevisionGraphLane(uniquePaths[i], i));
        }

        return lanes;
    }

    private static IReadOnlyList<IntegratedRecord> FilterIntegratedRecordsForDirection(
        IReadOnlyList<IntegratedRecord> records,
        string focusDepotFile,
        RevisionGraphDirection direction)
    {
        if (direction == RevisionGraphDirection.AncestorsAndDescendants || string.IsNullOrWhiteSpace(focusDepotFile))
        {
            return records;
        }

        List<IntegratedRecord> filtered = [];
        for (int i = 0; i < records.Count; i++)
        {
            IntegratedRecord record = records[i];
            bool include = direction switch
            {
                RevisionGraphDirection.AncestorsOnly => string.Equals(record.ToFile, focusDepotFile, StringComparison.Ordinal),
                RevisionGraphDirection.DescendantsOnly => string.Equals(record.FromFile, focusDepotFile, StringComparison.Ordinal),
                _ => true
            };

            if (include)
            {
                filtered.Add(record);
            }
        }

        return filtered;
    }

    private static RevisionGraphNodeId? ResolveFocusNodeId(IReadOnlyList<RevisionGraphNode> nodes, string depotFile)
    {
        RevisionGraphNode? focusNode = null;
        for (int i = 0; i < nodes.Count; i++)
        {
            RevisionGraphNode node = nodes[i];
            if (!string.Equals(node.DepotFile, depotFile, StringComparison.Ordinal))
            {
                continue;
            }

            if (focusNode == null || node.Revision > focusNode.Revision)
            {
                focusNode = node;
            }
        }

        if (focusNode != null)
        {
            return focusNode.Id;
        }

        return nodes.Count > 0 ? nodes[0].Id : null;
    }

    private async Task<IReadOnlyList<FileLogRecord>> LoadRelatedStreamFileHeadsAsync(
        string focusDepotFile,
        IReadOnlyList<string> includePathFilters,
        IReadOnlyList<string> excludePathFilters,
        CancellationToken cancellationToken)
    {
        if (!TryGetDepotRootPath(focusDepotFile, out string depotRootPath))
        {
            return [];
        }

        try
        {
            IReadOnlyList<StreamRecord> streams = await _perforceService.StreamsAsync(
                new StreamQuery
                {
                    PathSpec = $"{depotRootPath}/...",
                    IncludeUnloadedTaskStreams = true,
                    MaxResults = MaxRelatedStreamCandidates,
                    Fields = "Stream,Parent,Type,Name,Path"
                },
                cancellationToken).ConfigureAwait(false);
            List<string> candidatePaths = [];
            StreamRecord? focusStream = ResolveContainingStream(streams, focusDepotFile);
            if (focusStream != null)
            {
                string streamSuffix = focusDepotFile[focusStream.Stream.Length..];
                AppendMissingPaths(candidatePaths, BuildRelatedStreamFileCandidates(streams, focusStream.Stream, streamSuffix));
            }

            IReadOnlyList<FStatRecord> siblingDirectories = await _perforceService.DirsAsync([depotRootPath], cancellationToken).ConfigureAwait(false);
            AppendMissingPaths(candidatePaths, BuildRelatedDepotDirectoryFileCandidates(siblingDirectories, focusDepotFile));
            if (candidatePaths.Count == 0)
            {
                return [];
            }

            List<FileLogRecord> fileLogs = [];
            var options = new PerforceFileLogQueryOptions(
                MaxRevisions: 1,
                IncludeLongDescriptions: true,
                IncludeFileTypes: true);
            for (int i = 0; i < candidatePaths.Count; i++)
            {
                IReadOnlyList<FileLogRecord> candidateLogs = await _perforceService.FileLogAsync(
                    candidatePaths[i],
                    options,
                    cancellationToken).ConfigureAwait(false);
                AppendMissingFileLogs(fileLogs, ApplyPathFilters(candidateLogs, includePathFilters, excludePathFilters));
            }

            return fileLogs;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to load related stream revision graph lanes for {DepotFile}", focusDepotFile);
            return [];
        }
    }

    private static List<string> BuildRelatedStreamFileCandidates(
        IReadOnlyList<StreamRecord> streams,
        string focusStream,
        string suffix)
    {
        List<string> candidatePaths = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < streams.Count && candidatePaths.Count < MaxRelatedStreamCandidates; i++)
        {
            string stream = streams[i].Stream;
            if (string.IsNullOrWhiteSpace(stream) || string.Equals(stream, focusStream, StringComparison.Ordinal))
            {
                continue;
            }

            string candidate = $"{stream}{suffix}";
            if (seen.Add(candidate))
            {
                candidatePaths.Add(candidate);
            }
        }

        return candidatePaths;
    }

    private static List<string> BuildRelatedDepotDirectoryFileCandidates(
        IReadOnlyList<FStatRecord> siblingDirectories,
        string focusDepotFile)
    {
        if (!TryGetFirstLevelDepotPath(focusDepotFile, out string focusRoot))
        {
            return [];
        }

        string suffix = focusDepotFile[focusRoot.Length..];
        List<string> candidatePaths = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < siblingDirectories.Count && candidatePaths.Count < MaxRelatedStreamCandidates; i++)
        {
            string root = siblingDirectories[i].Dir;
            if (string.IsNullOrWhiteSpace(root) || string.Equals(root, focusRoot, StringComparison.Ordinal))
            {
                continue;
            }

            string candidate = $"{root}{suffix}";
            if (seen.Add(candidate))
            {
                candidatePaths.Add(candidate);
            }
        }

        return candidatePaths;
    }

    private static StreamRecord? ResolveContainingStream(IReadOnlyList<StreamRecord> streams, string depotFile)
    {
        StreamRecord? best = null;
        for (int i = 0; i < streams.Count; i++)
        {
            StreamRecord stream = streams[i];
            if (string.IsNullOrWhiteSpace(stream.Stream) || !IsDepotPathUnderStream(depotFile, stream.Stream))
            {
                continue;
            }

            if (best == null || stream.Stream.Length > best.Stream.Length)
            {
                best = stream;
            }
        }

        return best;
    }

    private static bool IsDepotPathUnderStream(string depotFile, string stream)
    {
        return depotFile.Length > stream.Length
            && depotFile.StartsWith(stream, StringComparison.Ordinal)
            && depotFile[stream.Length] == '/';
    }

    private static bool TryGetDepotRootPath(string depotFile, out string depotRootPath)
    {
        depotRootPath = string.Empty;
        if (string.IsNullOrWhiteSpace(depotFile) || !depotFile.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        int slashIndex = depotFile.IndexOf('/', 2);
        if (slashIndex <= 2)
        {
            return false;
        }

        depotRootPath = depotFile[..slashIndex];
        return true;
    }

    private static bool TryGetFirstLevelDepotPath(string depotFile, out string firstLevelDepotPath)
    {
        firstLevelDepotPath = string.Empty;
        if (!TryGetDepotRootPath(depotFile, out string depotRootPath))
        {
            return false;
        }

        int slashIndex = depotFile.IndexOf('/', depotRootPath.Length + 1);
        if (slashIndex <= depotRootPath.Length)
        {
            return false;
        }

        firstLevelDepotPath = depotFile[..slashIndex];
        return true;
    }

    private static void AppendMissingPaths(List<string> target, IReadOnlyList<string> candidates)
    {
        if (candidates.Count == 0)
        {
            return;
        }

        HashSet<string> existing = new(target, StringComparer.Ordinal);
        for (int i = 0; i < candidates.Count && target.Count < MaxRelatedStreamCandidates; i++)
        {
            string candidate = candidates[i];
            if (!string.IsNullOrWhiteSpace(candidate) && existing.Add(candidate))
            {
                target.Add(candidate);
            }
        }
    }

    private static void AppendMissingFileLogs(List<FileLogRecord> target, IReadOnlyList<FileLogRecord> candidates)
    {
        if (candidates.Count == 0)
        {
            return;
        }

        HashSet<string> existing = new(StringComparer.Ordinal);
        for (int i = 0; i < target.Count; i++)
        {
            existing.Add(target[i].DepotFile);
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            FileLogRecord candidate = candidates[i];
            if (!string.IsNullOrWhiteSpace(candidate.DepotFile) && candidate.Revisions.Count > 0 && existing.Add(candidate.DepotFile))
            {
                target.Add(candidate);
            }
        }
    }

    private static void AppendMissingRevisionFileLogs(List<FileLogRecord> target, IReadOnlyList<FileLogRecord> candidates)
    {
        if (candidates.Count == 0)
        {
            return;
        }

        HashSet<RevisionGraphNodeId> existing = BuildRevisionIdSet(target);
        for (int i = 0; i < candidates.Count; i++)
        {
            FileLogRecord candidate = candidates[i];
            if (string.IsNullOrWhiteSpace(candidate.DepotFile))
            {
                continue;
            }

            List<long> missingRevisions = [];
            for (int revisionIndex = 0; revisionIndex < candidate.Revisions.Count; revisionIndex++)
            {
                long revision = candidate.Revisions[revisionIndex];
                if (revision > 0 && !existing.Contains(new RevisionGraphNodeId(candidate.DepotFile, revision)))
                {
                    missingRevisions.Add(revision);
                }
            }

            if (missingRevisions.Count == 0)
            {
                continue;
            }

            target.Add(candidate);
            for (int revisionIndex = 0; revisionIndex < missingRevisions.Count; revisionIndex++)
            {
                existing.Add(new RevisionGraphNodeId(candidate.DepotFile, missingRevisions[revisionIndex]));
            }
        }
    }

    private static HashSet<RevisionGraphNodeId> BuildRevisionIdSet(IReadOnlyList<FileLogRecord> fileLogs)
    {
        HashSet<RevisionGraphNodeId> revisionIds = [];
        for (int i = 0; i < fileLogs.Count; i++)
        {
            FileLogRecord fileLog = fileLogs[i];
            if (string.IsNullOrWhiteSpace(fileLog.DepotFile))
            {
                continue;
            }

            for (int revisionIndex = 0; revisionIndex < fileLog.Revisions.Count; revisionIndex++)
            {
                long revision = fileLog.Revisions[revisionIndex];
                if (revision > 0)
                {
                    revisionIds.Add(new RevisionGraphNodeId(fileLog.DepotFile, revision));
                }
            }
        }

        return revisionIds;
    }

    private static List<string> NormalizePathFilters(IReadOnlyList<string> rawFilters)
    {
        List<string> normalized = [];
        for (int i = 0; i < rawFilters.Count; i++)
        {
            string candidate = rawFilters[i].Trim();
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                normalized.Add(candidate);
            }
        }

        return normalized;
    }

    private static bool MatchesAnyFilter(string path, IReadOnlyList<string> filters)
    {
        for (int i = 0; i < filters.Count; i++)
        {
            if (path.Contains(filters[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
