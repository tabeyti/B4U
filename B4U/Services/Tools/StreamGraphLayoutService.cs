using System;
using System.Collections.Generic;
using B4U.Models.Streams;
using B4U.Perforce.Records;
using B4U.Services.Base;

namespace B4U.Services.Tools;

public sealed class StreamGraphLayoutService : IStreamGraphLayoutService
{
    private const double OriginX = 56;
    private const double OriginY = 72;
    private const double ColumnWidth = 260;
    private const double BandHeight = 150;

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

        Dictionary<string, StreamGraphLayoutPosition> positions = new(streamByPath.Count, StringComparer.OrdinalIgnoreCase);
        foreach ((string streamPath, StreamRecord stream) in streamByPath)
        {
            int depth = ComputeDepth(stream, streamByPath);
            int band = ComputeBand(stream, streamByPath);
            double x = OriginX + (depth * ColumnWidth);
            double y = OriginY + ((band + 2) * BandHeight);
            positions[streamPath] = new StreamGraphLayoutPosition(x, y, depth, band);
        }

        return positions;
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
}
