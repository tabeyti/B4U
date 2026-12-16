using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;

namespace B4U.Services;

/// <summary>
/// Provides depot-root and immediate-child suggestions using Perforce metadata.
/// </summary>
public sealed class DepotPathSuggestionService : IDepotPathSuggestionService
{
    private const int MaxSuggestions = 50;
    private readonly PerforceService _perforceService;

    /// <summary>
    /// Initializes a new instance of the <see cref="DepotPathSuggestionService"/> class.
    /// </summary>
    public DepotPathSuggestionService(PerforceService perforceService)
    {
        _perforceService = perforceService;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetSuggestionsAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        string normalized = Normalize(path);
        if (normalized.Length == 0)
        {
            return [];
        }

        if (ShouldSuggestDepotRoots(normalized))
        {
            return await GetDepotRootsAsync(normalized.Trim('/'), cancellationToken).ConfigureAwait(false);
        }

        bool hasTrailingSeparator = normalized.EndsWith("/", StringComparison.Ordinal);
        string withoutTrailingSeparator = normalized.TrimEnd('/');
        int separatorIndex = withoutTrailingSeparator.LastIndexOf('/');
        if (separatorIndex <= 1)
        {
            return [];
        }

        string parentPath = hasTrailingSeparator
            ? withoutTrailingSeparator
            : withoutTrailingSeparator[..separatorIndex];
        string namePrefix = hasTrailingSeparator
            ? string.Empty
            : withoutTrailingSeparator[(separatorIndex + 1)..];

        IReadOnlyList<FStatRecord> records = await _perforceService
            .FstatAsync($"{parentPath}/*", cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return BuildChildSuggestions(records, namePrefix);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetChildrenAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        string normalized = Normalize(path);
        if (normalized is "" or "/" or "//")
        {
            return await GetDepotRootsAsync(string.Empty, cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<FStatRecord> childRecords = await _perforceService
            .FstatAsync($"{normalized.TrimEnd('/')}/*", cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<string> children = BuildChildSuggestions(childRecords, string.Empty);
        if (children.Count > 0)
        {
            return children;
        }

        int separatorIndex = normalized.TrimEnd('/').LastIndexOf('/');
        if (separatorIndex <= 1)
        {
            return await GetDepotRootsAsync(string.Empty, cancellationToken).ConfigureAwait(false);
        }

        string parentPath = normalized.TrimEnd('/')[..separatorIndex];
        IReadOnlyList<FStatRecord> siblingRecords = await _perforceService
            .FstatAsync($"{parentPath}/*", cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return BuildChildSuggestions(siblingRecords, string.Empty);
    }

    private async Task<IReadOnlyList<string>> GetDepotRootsAsync(
        string namePrefix,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DepotRecord> depots = await _perforceService
            .DepotsAsync(cancellationToken)
            .ConfigureAwait(false);
        var matches = new List<string>(Math.Min(depots.Count, MaxSuggestions));
        foreach (DepotRecord depot in depots)
        {
            if (depot.Name.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add($"//{depot.Name}");
            }
        }

        matches.Sort(StringComparer.OrdinalIgnoreCase);
        return TakeFirst(matches);
    }

    private static IReadOnlyList<string> BuildChildSuggestions(
        IReadOnlyList<FStatRecord> records,
        string namePrefix)
    {
        var matches = new List<(string Path, bool IsDirectory)>(records.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FStatRecord record in records)
        {
            string candidatePath = record.IsDirectory ? record.Dir : record.DepotFile;
            if (string.IsNullOrWhiteSpace(candidatePath) || !seen.Add(candidatePath))
            {
                continue;
            }

            int separatorIndex = candidatePath.LastIndexOf('/');
            string candidateName = separatorIndex >= 0 ? candidatePath[(separatorIndex + 1)..] : candidatePath;
            if (candidateName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add((candidatePath, record.IsDirectory));
            }
        }

        matches.Sort(static (left, right) =>
        {
            if (left.IsDirectory != right.IsDirectory)
            {
                return left.IsDirectory ? -1 : 1;
            }

            return StringComparer.OrdinalIgnoreCase.Compare(left.Path, right.Path);
        });

        int count = Math.Min(matches.Count, MaxSuggestions);
        var result = new string[count];
        for (int index = 0; index < count; index++)
        {
            result[index] = matches[index].Path;
        }

        return result;
    }

    private static IReadOnlyList<string> TakeFirst(List<string> matches)
    {
        if (matches.Count <= MaxSuggestions)
        {
            return matches;
        }

        return matches.GetRange(0, MaxSuggestions);
    }

    private static string Normalize(string path)
    {
        string normalized = path.Trim();
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        return normalized.StartsWith("//", StringComparison.Ordinal)
            ? normalized
            : $"//{normalized.TrimStart('/')}";
    }

    private static bool ShouldSuggestDepotRoots(string path)
    {
        if (path is "/" or "//")
        {
            return true;
        }

        return path[2..].IndexOf('/') < 0;
    }
}
