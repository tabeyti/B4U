using System;
using B4U.Models.RevisionGraph;

namespace B4U.Services.Tools;

internal static class RevisionGraphIntegrationNormalizer
{
    public static RevisionGraphEdgeKind ToEdgeKind(string how)
    {
        if (string.IsNullOrWhiteSpace(how))
        {
            return RevisionGraphEdgeKind.Unknown;
        }

        return how.Trim().ToLowerInvariant() switch
        {
            "branch from" => RevisionGraphEdgeKind.BranchFrom,
            "branch into" => RevisionGraphEdgeKind.BranchInto,
            "merge from" => RevisionGraphEdgeKind.MergeFrom,
            "merge into" => RevisionGraphEdgeKind.MergeInto,
            "copy from" => RevisionGraphEdgeKind.CopyFrom,
            "copy into" => RevisionGraphEdgeKind.CopyInto,
            "ignored" => RevisionGraphEdgeKind.Ignored,
            "delete from" => RevisionGraphEdgeKind.DeleteFrom,
            "delete into" => RevisionGraphEdgeKind.DeleteInto,
            "undid" => RevisionGraphEdgeKind.Undo,
            "undone by" => RevisionGraphEdgeKind.UndoneBy,
            "moved from" => RevisionGraphEdgeKind.Rename,
            "moved into" => RevisionGraphEdgeKind.Rename,
            _ => RevisionGraphEdgeKind.Unknown
        };
    }

    public static bool TryParseRepresentativeRevision(string rawRev, out long revision)
    {
        revision = 0;
        if (string.IsNullOrWhiteSpace(rawRev))
        {
            return false;
        }

        string value = rawRev.Trim();
        if (value.StartsWith('#'))
        {
            value = value[1..];
        }

        string[] parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            string candidate = parts[i];
            if (candidate.StartsWith('#'))
            {
                candidate = candidate[1..];
            }

            if (long.TryParse(candidate, out long parsed) && parsed > 0)
            {
                revision = parsed;
                return true;
            }
        }

        return false;
    }
}
