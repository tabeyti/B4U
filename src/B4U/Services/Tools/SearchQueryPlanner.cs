using System;
using System.Collections.Generic;
using System.Linq;
using B4U.Models.Search;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Default Search tool query planner.
/// </summary>
public sealed class SearchQueryPlanner : ISearchQueryPlanner
{
    private const int MinimumGlobalFileSearchLength = 2;

    /// <inheritdoc />
    public SearchQueryPlan Plan(SearchQuery query)
    {
        SearchQuery normalized = Normalize(query);
        var reasons = new List<string>();
        var suggestions = new List<string>();
        var commands = new List<PlannedPerforceCommand>();

        string filespec = BuildFilespec(normalized);
        bool hasExactChanges = normalized.ChangeIds.Count > 0;
        bool hasPathBound = !IsDepotWide(filespec);
        bool hasRangeBound = !string.IsNullOrWhiteSpace(normalized.StartChange)
            || !string.IsNullOrWhiteSpace(normalized.EndChange)
            || normalized.StartDate.HasValue
            || normalized.EndDate.HasValue;
        bool hasUserOrClientBound = !string.IsNullOrWhiteSpace(normalized.User) || !string.IsNullOrWhiteSpace(normalized.Client);
        bool hasDescriptionFilter = !string.IsNullOrWhiteSpace(normalized.DescriptionContains);
        bool hasChangedFileFilter = !string.IsNullOrWhiteSpace(normalized.ChangedFileContains);

        SearchCost cost;
        if (hasExactChanges)
        {
            cost = hasChangedFileFilter ? SearchCost.Bounded : SearchCost.Fast;
            reasons.Add("Exact submitted changelist lookup uses an @=change revision filespec.");
            if (hasChangedFileFilter)
            {
                reasons.Add("Matching file metadata is requested for the exact changelist.");
            }
            foreach (string changeId in normalized.ChangeIds)
            {
                commands.Add(BuildExactCommand(normalized with { ChangeIds = [changeId] }, filespec));
            }
        }
        else
        {
            commands.Add(BuildChangesCommand(normalized, filespec));
            if ((hasDescriptionFilter || hasChangedFileFilter)
                && IsDepotWide(filespec)
                && !hasRangeBound
                && !hasUserOrClientBound
                && normalized.MaxResults > 1000)
            {
                cost = SearchCost.Blocked;
                reasons.Add("Client-side changelist filtering over the entire depot has no strong bound.");
                suggestions.Add("Add a path, CL range, user, client, or lower max results.");
            }
            else if (hasDescriptionFilter || hasChangedFileFilter || normalized.IncludeFileDetails)
            {
                cost = SearchCost.Expensive;
                if (hasDescriptionFilter)
                {
                    reasons.Add($"Description text is checked within the newest {normalized.MaxResults} server matches.");
                }

                if (hasChangedFileFilter)
                {
                    reasons.Add($"Matching file metadata is requested for up to {normalized.MaxResults} server matches.");
                }

                suggestions.Add("Add a path, date, changelist range, user, or workspace to search a more precise candidate set.");
            }
            else if (hasPathBound && (hasRangeBound || normalized.MaxResults <= 1000))
            {
                cost = SearchCost.Fast;
                reasons.Add("The query uses a bounded filespec and server-side filters.");
            }
            else if (hasPathBound || hasRangeBound || hasUserOrClientBound || normalized.MaxResults <= 500)
            {
                cost = SearchCost.Bounded;
                reasons.Add("The query has server-side bounds and a result limit.");
            }
            else
            {
                cost = SearchCost.Blocked;
                reasons.Add("Entire-depot search needs a stronger bound.");
                suggestions.Add("Choose a narrower scope, enter a CL range, or add user/client filters.");
            }
        }

        return new SearchQueryPlan
        {
            Query = normalized,
            Cost = cost,
            Summary = BuildSummary(normalized, cost, filespec),
            Reasons = reasons,
            Suggestions = suggestions,
            Commands = commands
        };
    }

    /// <inheritdoc />
    public FileSearchPlan PlanFiles(FileSearchQuery query)
    {
        FileSearchQuery normalized = NormalizeFileQuery(query);
        var guidance = new List<string>();

        if (string.IsNullOrWhiteSpace(normalized.SearchText))
        {
            guidance.Add("Enter a file name or part of a path.");
            return new FileSearchPlan
            {
                Query = normalized,
                Cost = SearchCost.Blocked,
                Summary = "Enter a file name to search the depot.",
                Guidance = guidance
            };
        }

        if (normalized.Scope == SearchScope.EntireDepot
            && normalized.SearchText.Length < MinimumGlobalFileSearchLength)
        {
            guidance.Add("Use at least two characters for an entire-depot file search, or choose a narrower scope.");
            return new FileSearchPlan
            {
                Query = normalized,
                Cost = SearchCost.Blocked,
                Summary = "The entire-depot search needs a longer file fragment.",
                Guidance = guidance
            };
        }

        string filespec = BuildFileSearchFilespec(normalized);
        var args = new List<string>();
        if (!normalized.IncludeDeleted)
        {
            args.Add("-e");
        }

        if (normalized.IgnoreCase)
        {
            args.Add("-i");
        }

        args.Add("-m");
        args.Add(normalized.MaxResults.ToString());
        args.Add(filespec);

        bool isNarrowScope = normalized.Scope != SearchScope.EntireDepot;
        SearchCost cost = isNarrowScope || normalized.MatchMode == FileNameMatchMode.Exact
            ? SearchCost.Fast
            : SearchCost.Bounded;

        return new FileSearchPlan
        {
            Query = normalized,
            Cost = cost,
            Summary = $"{DescribeFileMatch(normalized)} under {ResolveScopeRoot(normalized.Scope, normalized.ExplicitPath)}, max {normalized.MaxResults}",
            Guidance = guidance,
            Command = new PlannedPerforceCommand("files", args)
        };
    }

    /// <summary>
    /// Builds the normalized filespec used by Search changelist commands.
    /// </summary>
    /// <param name="query">The normalized query.</param>
    /// <returns>A Perforce filespec.</returns>
    public static string BuildFilespec(SearchQuery query)
    {
        string root = query.Scope switch
        {
            SearchScope.ExplicitDepotPath when !string.IsNullOrWhiteSpace(query.ExplicitPath) => NormalizePath(query.ExplicitPath),
            SearchScope.EntireDepot => "//...",
            _ when !string.IsNullOrWhiteSpace(query.ExplicitPath) => NormalizePath(query.ExplicitPath),
            _ => "//..."
        };

        string filespec = string.IsNullOrWhiteSpace(query.PathFragment)
            ? EnsureRecursivePath(root)
            : CombinePathFragment(root, query.PathFragment);

        string? revisionRange = BuildRevisionRange(
            query.StartChange,
            query.EndChange,
            query.StartDate,
            query.EndDate);
        if (revisionRange != null)
        {
            filespec = $"{filespec}{revisionRange}";
        }

        return filespec;
    }

    /// <summary>
    /// Builds the literal substring filespec used to find matching files in candidate changelists.
    /// </summary>
    /// <param name="query">The changelist query containing scope and changed-file text.</param>
    /// <returns>A filespec with a server-side case-insensitive substring pattern.</returns>
    public static string BuildChangedFileFilespec(SearchQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.ChangedFileContains))
        {
            return BuildFilespec(query with
            {
                StartChange = null,
                EndChange = null,
                StartDate = null,
                EndDate = null
            });
        }

        string root = query.Scope switch
        {
            SearchScope.ExplicitDepotPath when !string.IsNullOrWhiteSpace(query.ExplicitPath) => NormalizePath(query.ExplicitPath),
            SearchScope.EntireDepot => "//...",
            _ when !string.IsNullOrWhiteSpace(query.ExplicitPath) => NormalizePath(query.ExplicitPath),
            _ => "//..."
        };
        string normalizedRoot = RemoveTrailingRecursive(EnsureRecursivePath(root)).TrimEnd('/');
        string escapedSubstring = EscapeFilespecLiteral(query.ChangedFileContains);
        string prefix = normalizedRoot.Length == 0 ? "//" : $"{normalizedRoot}/";
        return $"{prefix}...{escapedSubstring.Trim('/')}...";
    }

    private static SearchQuery Normalize(SearchQuery query)
    {
        string? start = NullIfWhiteSpace(query.StartChange);
        string? end = NullIfWhiteSpace(query.EndChange);
        if (long.TryParse(start, out long startValue)
            && long.TryParse(end, out long endValue)
            && startValue > endValue)
        {
            (start, end) = (end, start);
        }

        return query with
        {
            ExplicitPath = NullIfWhiteSpace(query.ExplicitPath),
            StartChange = start,
            EndChange = end,
            User = NullIfWhiteSpace(query.User),
            Client = NullIfWhiteSpace(query.Client),
            DescriptionContains = NullIfWhiteSpace(query.DescriptionContains),
            ChangedFileContains = NullIfWhiteSpace(query.ChangedFileContains),
            PathFragment = NullIfWhiteSpace(query.PathFragment),
            StartDate = NormalizeStartDate(query.StartDate, query.EndDate),
            EndDate = NormalizeEndDate(query.StartDate, query.EndDate),
            MaxResults = Math.Clamp(query.MaxResults, 1, 5000)
        };
    }

    private static FileSearchQuery NormalizeFileQuery(FileSearchQuery query)
    {
        DateTimeOffset? startDate = NormalizeStartDate(query.StartDate, query.EndDate);
        DateTimeOffset? endDate = NormalizeEndDate(query.StartDate, query.EndDate);
        string? startChange = NullIfWhiteSpace(query.StartChange);
        string? endChange = NullIfWhiteSpace(query.EndChange);
        if (long.TryParse(startChange, out long startValue)
            && long.TryParse(endChange, out long endValue)
            && startValue > endValue)
        {
            (startChange, endChange) = (endChange, startChange);
        }

        return query with
        {
            SearchText = query.SearchText.Trim().Replace('\\', '/'),
            ExplicitPath = NullIfWhiteSpace(query.ExplicitPath),
            StartChange = startChange,
            EndChange = endChange,
            StartDate = startDate,
            EndDate = endDate,
            MaxResults = Math.Clamp(query.MaxResults, 1, 5000)
        };
    }

    private static string BuildFileSearchFilespec(FileSearchQuery query)
    {
        string searchText = query.SearchText.Trim('/');
        string filespec;
        if (query.SearchText.StartsWith("//", StringComparison.Ordinal))
        {
            filespec = query.SearchText;
        }
        else
        {
            string root = ResolveScopeRoot(query.Scope, query.ExplicitPath);
            string prefix = string.Equals(root, "//...", StringComparison.Ordinal)
                ? "//"
                : $"{RemoveTrailingRecursive(EnsureRecursivePath(root)).TrimEnd('/')}/";
            bool containsPath = searchText.Contains('/', StringComparison.Ordinal);
            filespec = query.MatchMode switch
            {
                FileNameMatchMode.Exact => $"{prefix}.../{searchText}",
                FileNameMatchMode.StartsWith => $"{prefix}.../{searchText}*",
                FileNameMatchMode.EndsWith => $"{prefix}.../*{searchText}",
                _ when containsPath => $"{prefix}...{searchText}...",
                _ => $"{prefix}.../*{searchText}*"
            };
        }

        string? revisionRange = BuildRevisionRange(
            query.StartChange,
            query.EndChange,
            query.StartDate,
            query.EndDate);
        return revisionRange == null ? filespec : $"{filespec}{revisionRange}";
    }

    private static string ResolveScopeRoot(SearchScope scope, string? explicitPath) =>
        scope switch
        {
            SearchScope.EntireDepot => "//...",
            _ when !string.IsNullOrWhiteSpace(explicitPath) => NormalizePath(explicitPath),
            _ => "//..."
        };

    private static string? BuildRevisionRange(
        string? startChange,
        string? endChange,
        DateTimeOffset? startDate,
        DateTimeOffset? endDate)
    {
        if (startDate.HasValue || endDate.HasValue)
        {
            string start = (startDate ?? DateTimeOffset.UnixEpoch).ToString("yyyy/MM/dd:00:00:00");
            string end = (endDate ?? DateTimeOffset.Now).ToString("yyyy/MM/dd:23:59:59");
            return $"@{start},@{end}";
        }

        if (string.IsNullOrWhiteSpace(startChange) && string.IsNullOrWhiteSpace(endChange))
        {
            return null;
        }

        string startRevision = string.IsNullOrWhiteSpace(startChange) ? "1" : startChange;
        string endRevision = string.IsNullOrWhiteSpace(endChange) ? "now" : endChange;
        return $"@{startRevision},@{endRevision}";
    }

    private static DateTimeOffset? NormalizeStartDate(DateTimeOffset? start, DateTimeOffset? end) =>
        start.HasValue && end.HasValue && start > end ? end : start;

    private static DateTimeOffset? NormalizeEndDate(DateTimeOffset? start, DateTimeOffset? end) =>
        start.HasValue && end.HasValue && start > end ? start : end;

    private static string DescribeFileMatch(FileSearchQuery query) =>
        query.MatchMode switch
        {
            FileNameMatchMode.Exact => $"Files named '{query.SearchText}'",
            FileNameMatchMode.StartsWith => $"File names starting with '{query.SearchText}'",
            FileNameMatchMode.EndsWith => $"File names ending with '{query.SearchText}'",
            _ => $"Files containing '{query.SearchText}'"
        };

    private static PlannedPerforceCommand BuildExactCommand(SearchQuery query, string filespec)
    {
        var args = new List<string>();
        AddDescriptionArgs(args, query.DescriptionMode);
        args.Add("-m");
        args.Add("1");
        args.Add("-t");

        string firstChangeId = query.ChangeIds.FirstOrDefault() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(firstChangeId))
        {
            args.Add(BuildExactChangeFileSpec(filespec, firstChangeId));
        }

        return new PlannedPerforceCommand("changes", args);
    }

    private static PlannedPerforceCommand BuildChangesCommand(SearchQuery query, string filespec)
    {
        var args = new List<string> { "-m", query.MaxResults.ToString() };
        AddDescriptionArgs(args, query.DescriptionMode);

        if (query.Status != ChangeSearchStatus.Any)
        {
            args.Add("-s");
            args.Add(ToP4Status(query.Status));
        }

        if (!string.IsNullOrWhiteSpace(query.User))
        {
            args.Add("-u");
            args.Add(query.User);
        }

        if (!string.IsNullOrWhiteSpace(query.Client))
        {
            args.Add("-c");
            args.Add(query.Client);
        }

        if (query.IncludeIntegratedChanges)
        {
            args.Add("-i");
        }

        args.Add("-t");
        args.Add(filespec);
        return new PlannedPerforceCommand("changes", args);
    }

    private static void AddDescriptionArgs(List<string> args, SearchDescriptionMode mode)
    {
        if (mode == SearchDescriptionMode.Full)
        {
            args.Add("-l");
        }
        else if (mode == SearchDescriptionMode.Preview)
        {
            args.Add("-L");
        }
    }

    private static string BuildSummary(SearchQuery query, SearchCost cost, string filespec) =>
        $"{cost}: {query.Status} changes under {filespec}, max {query.MaxResults}";

    private static string ToP4Status(ChangeSearchStatus status) =>
        status switch
        {
            ChangeSearchStatus.Pending => "pending",
            ChangeSearchStatus.Shelved => "shelved",
            _ => "submitted"
        };

    private static string CombinePathFragment(string root, string fragment)
    {
        string normalizedRoot = RemoveTrailingRecursive(EnsureRecursivePath(NormalizePath(root))).TrimEnd('/');
        string normalizedFragment = NormalizePath(fragment).Trim('/');
        string pattern = normalizedFragment.Contains('*', StringComparison.Ordinal) || normalizedFragment.Contains("...", StringComparison.Ordinal)
            ? normalizedFragment
            : $".../{normalizedFragment}...";
        string prefix = normalizedRoot.Length == 0 ? "//" : $"{normalizedRoot}/";
        return $"{prefix}{pattern}";
    }

    private static string EscapeFilespecLiteral(string value) => NormalizePath(value)
        .Replace("%", "%25", StringComparison.Ordinal)
        .Replace("@", "%40", StringComparison.Ordinal)
        .Replace("#", "%23", StringComparison.Ordinal)
        .Replace("*", "%2A", StringComparison.Ordinal);

    private static string NormalizePath(string value) => value.Replace('\\', '/').Trim();

    private static string RemoveTrailingRecursive(string value)
    {
        const string suffix = "/...";
        return value.EndsWith(suffix, StringComparison.Ordinal) ? value[..^suffix.Length] : value;
    }

    private static string EnsureRecursivePath(string path)
    {
        if (path.Contains('@', StringComparison.Ordinal) || path.EndsWith("/...", StringComparison.Ordinal) || path.Contains('*', StringComparison.Ordinal))
        {
            return path;
        }

        if (path.EndsWith("...", StringComparison.Ordinal))
        {
            return path;
        }

        return $"{path.TrimEnd('/')}/...";
    }

    private static bool IsDepotWide(string filespec) =>
        string.Equals(filespec, "//...", StringComparison.Ordinal) || filespec.StartsWith("//...@", StringComparison.Ordinal);

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string BuildExactChangeFileSpec(string fileSpec, string changeId)
    {
        int revisionIndex = fileSpec.IndexOf('@', StringComparison.Ordinal);
        string baseSpec = revisionIndex >= 0 ? fileSpec[..revisionIndex] : fileSpec;
        return $"{baseSpec}@={changeId}";
    }
}
