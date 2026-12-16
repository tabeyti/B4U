using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Models;

/// <summary>
/// Describes the most recent successful sync in the active workspace.
/// </summary>
public sealed record LastSyncInfo
{
    /// <summary>
    /// Gets the resolved changelist or requested revision label.
    /// </summary>
    public required string Target { get; init; }

    /// <summary>
    /// Gets the requested sync scope.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the time at which the sync completed.
    /// </summary>
    public required DateTimeOffset CompletedAt { get; init; }

    /// <summary>
    /// Gets the compact text shown in the application status bar.
    /// </summary>
    public string DisplayText => $"Last sync: {Target} at {Path}";

    internal static LastSyncInfo Create(
        string? resolvedChangeId,
        IReadOnlyList<string> paths,
        string? revision,
        DateTimeOffset completedAt)
    {
        return new LastSyncInfo
        {
            Target = BuildTarget(resolvedChangeId, paths, revision),
            Path = BuildPathSummary(paths),
            CompletedAt = completedAt
        };
    }

    internal static string? FindRequestedChangeId(IReadOnlyList<string> paths, string? revision)
    {
        string? revisionChangeId = ParseChangeId(revision);
        if (revisionChangeId is not null)
        {
            return revisionChangeId;
        }

        for (int index = 0; index < paths.Count; index++)
        {
            string? pathChangeId = ParseChangeId(paths[index]);
            if (pathChangeId is not null)
            {
                return pathChangeId;
            }
        }

        return null;
    }

    private static string BuildTarget(
        string? resolvedChangeId,
        IReadOnlyList<string> paths,
        string? revision)
    {
        if (!string.IsNullOrWhiteSpace(resolvedChangeId))
        {
            return $"CL {resolvedChangeId}";
        }

        string requestedTarget = revision
            ?? paths.FirstOrDefault(static path => path.StartsWith('@') || path.StartsWith('#'))
            ?? "#head";

        if (requestedTarget.Equals("#head", StringComparison.OrdinalIgnoreCase))
        {
            return "head";
        }

        if (requestedTarget.StartsWith('@'))
        {
            return $"label {requestedTarget[1..]}";
        }

        return $"revision {requestedTarget}";
    }

    private static string BuildPathSummary(IReadOnlyList<string> paths)
    {
        var normalizedPaths = new List<string>(paths.Count);
        for (int index = 0; index < paths.Count; index++)
        {
            string? normalizedPath = NormalizePath(paths[index]);
            if (!string.IsNullOrWhiteSpace(normalizedPath))
            {
                normalizedPaths.Add(normalizedPath);
            }
        }

        if (normalizedPaths.Count == 0)
        {
            return "//...";
        }

        return normalizedPaths.Count == 1
            ? normalizedPaths[0]
            : $"{normalizedPaths[0]} (+{normalizedPaths.Count - 1} {GetAdditionalPathLabel(normalizedPaths.Count - 1)})";
    }

    private static string GetAdditionalPathLabel(int count) => count == 1 ? "path" : "paths";

    private static string? ParseChangeId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        int markerIndex = value.LastIndexOf('@');
        if (markerIndex < 0 || markerIndex == value.Length - 1)
        {
            return null;
        }

        ReadOnlySpan<char> candidate = value.AsSpan(markerIndex + 1);
        return candidate.Length > 0 && IsAsciiDigits(candidate)
            ? candidate.ToString()
            : null;
    }

    private static string? NormalizePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value[0] is '@' or '#')
        {
            return null;
        }

        int revisionIndex = value.IndexOfAny(['#', '@']);
        return revisionIndex >= 0 ? value[..revisionIndex] : value;
    }

    private static bool IsAsciiDigits(ReadOnlySpan<char> value)
    {
        for (int index = 0; index < value.Length; index++)
        {
            if (value[index] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}
