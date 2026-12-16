using System;
using System.Collections.Generic;
using System.Linq;
using B4U.Models.Streams;
using B4U.Perforce.Records;
using B4U.Services.Base;

namespace B4U.Services.Tools;

public sealed class StreamGraphLayoutService : IStreamGraphLayoutService
{
    private const double OriginX = 72;
    private const double OriginY = 96;
    private const double ColumnWidth = 320;
    private const double BandHeight = 190;
    private const double SiblingOffset = 132;
    private const double MinimumRowSpacing = 78;

    public IReadOnlyDictionary<string, StreamGraphLayoutPosition> ComputeLayout(
        IReadOnlyList<StreamRecord> streams,
        string? focusStream = null)
    {
        Dictionary<string, StreamRecord> streamByPath = new(streams.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < streams.Count; i++)
        {
            StreamRecord stream = streams[i];
            if (string.IsNullOrWhiteSpace(stream.Stream))
            {
                continue;
            }

            streamByPath[stream.Stream] = stream;
        }

        var layoutInputs = new List<(string StreamPath, StreamRecord Stream, int Depth, int Band)>(streamByPath.Count);
        foreach ((string streamPath, StreamRecord stream) in streamByPath)
        {
            int depth = ComputeDepth(stream, streamByPath);
            int band = ComputeBand(stream, streamByPath);
            layoutInputs.Add((streamPath, stream, depth, band));
        }

        Dictionary<string, StreamGraphLayoutPosition> preferredPositions = new(streamByPath.Count, StringComparer.OrdinalIgnoreCase);
        var grouped = layoutInputs
            .GroupBy(item => (item.Depth, item.Band))
            .OrderBy(group => group.Key.Depth)
            .ThenBy(group => group.Key.Band);
        foreach (var group in grouped)
        {
            List<(string StreamPath, StreamRecord Stream, int Depth, int Band)> items = group
                .OrderBy(item => GetSiblingSortKey(item.Stream), StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.StreamPath, StringComparer.OrdinalIgnoreCase)
                .ToList();
            double centerOffset = (items.Count - 1) * SiblingOffset / 2d;
            for (int i = 0; i < items.Count; i++)
            {
                (string streamPath, _, int depth, int band) = items[i];
                double x = OriginX + (depth * ColumnWidth);
                double y = OriginY + ((band + 2) * BandHeight) + (i * SiblingOffset) - centerOffset;
                preferredPositions[streamPath] = new StreamGraphLayoutPosition(x, y, depth, band);
            }
        }

        return ResolveColumnOverlaps(preferredPositions);
    }

    private static IReadOnlyDictionary<string, StreamGraphLayoutPosition> ResolveColumnOverlaps(
        IReadOnlyDictionary<string, StreamGraphLayoutPosition> preferredPositions)
    {
        Dictionary<string, StreamGraphLayoutPosition> positions = new(preferredPositions.Count, StringComparer.OrdinalIgnoreCase);
        var columns = preferredPositions
            .OrderBy(item => item.Value.Depth)
            .ThenBy(item => item.Value.Y)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .GroupBy(item => item.Value.Depth);

        foreach (var column in columns)
        {
            double nextY = double.NegativeInfinity;
            foreach (KeyValuePair<string, StreamGraphLayoutPosition> item in column)
            {
                StreamGraphLayoutPosition preferred = item.Value;
                double y = Math.Max(preferred.Y, nextY);
                positions[item.Key] = preferred with { Y = y };
                nextY = y + MinimumRowSpacing;
            }
        }

        return positions;
    }

    public IReadOnlyList<StreamGraphEdge> BuildEdges(IReadOnlyList<StreamRecord> streams)
    {
        var streamPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < streams.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(streams[i].Stream))
            {
                streamPaths.Add(streams[i].Stream);
            }
        }

        var edges = new List<StreamGraphEdge>();
        for (int i = 0; i < streams.Count; i++)
        {
            StreamRecord stream = streams[i];
            if (string.IsNullOrWhiteSpace(stream.Stream)
                || string.IsNullOrWhiteSpace(stream.Parent)
                || string.Equals(stream.Parent, "none", StringComparison.OrdinalIgnoreCase)
                || !streamPaths.Contains(stream.Parent))
            {
                continue;
            }

            edges.Add(new StreamGraphEdge(stream.Parent, stream.Stream));
        }

        edges.Sort((left, right) =>
        {
            int parent = string.Compare(left.ParentStream, right.ParentStream, StringComparison.OrdinalIgnoreCase);
            return parent != 0
                ? parent
                : string.Compare(left.ChildStream, right.ChildStream, StringComparison.OrdinalIgnoreCase);
        });
        return edges;
    }

    private static int ComputeDepth(StreamRecord stream, IReadOnlyDictionary<string, StreamRecord> streamByPath)
    {
        int depth = 0;
        string parent = stream.Parent;
        var guard = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (!string.IsNullOrWhiteSpace(parent)
               && !string.Equals(parent, "none", StringComparison.OrdinalIgnoreCase)
               && streamByPath.TryGetValue(parent, out StreamRecord? parentRecord))
        {
            if (!guard.Add(parentRecord.Stream))
            {
                break;
            }

            depth++;
            parent = parentRecord.Parent;
        }

        return depth;
    }

    private static int ComputeBand(StreamRecord stream, IReadOnlyDictionary<string, StreamRecord> streamByPath)
    {
        string type = stream.Type ?? string.Empty;
        if (type.Contains("mainline", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (type.Contains("release", StringComparison.OrdinalIgnoreCase) || type.Contains("sparserel", StringComparison.OrdinalIgnoreCase))
        {
            return -1;
        }

        if (type.Contains("development", StringComparison.OrdinalIgnoreCase) || type.Contains("sparsedev", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if ((type.Contains("virtual", StringComparison.OrdinalIgnoreCase) || type.Contains("task", StringComparison.OrdinalIgnoreCase))
            && !string.IsNullOrWhiteSpace(stream.Parent)
            && streamByPath.TryGetValue(stream.Parent, out StreamRecord? parent))
        {
            return ComputeBand(parent, streamByPath);
        }

        return 0;
    }

    private static string GetSiblingSortKey(StreamRecord stream)
    {
        return string.IsNullOrWhiteSpace(stream.Parent)
            ? stream.Stream
            : $"{stream.Parent}/{stream.Stream}";
    }
}
