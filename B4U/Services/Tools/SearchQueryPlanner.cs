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
        bool hasRangeBound = !string.IsNullOrWhiteSpace(normalized.StartChange) || !string.IsNullOrWhiteSpace(normalized.EndChange);
        bool hasUserOrClientBound = !string.IsNullOrWhiteSpace(normalized.User) || !string.IsNullOrWhiteSpace(normalized.Client);
        bool hasDescriptionFilter = !string.IsNullOrWhiteSpace(normalized.DescriptionContains);

        SearchCost cost;
        if (hasExactChanges)
        {
            cost = SearchCost.Fast;
            reasons.Add("Exact changelist lookup uses p4 changes -e.");
            commands.Add(BuildExactCommand(normalized, filespec));
        }
        else
        {
            commands.Add(BuildChangesCommand(normalized, filespec));
            if (hasDescriptionFilter && IsDepotWide(filespec) && !hasRangeBound && !hasUserOrClientBound && normalized.MaxResults > 100)
            {
                cost = SearchCost.Blocked;
                reasons.Add("Description search over the entire depot has no strong bound.");
                suggestions.Add("Add a path, CL range, user, client, or lower max results.");
            }
            else if (hasDescriptionFilter || normalized.IncludeFileDetails)
            {
                cost = SearchCost.Expensive;
                reasons.Add("This search needs client-side filtering or lazy enrichment.");
                suggestions.Add("Use a path, range, user, or client filter to reduce candidate results.");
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

        if (!string.IsNullOrWhiteSpace(query.StartChange) || !string.IsNullOrWhiteSpace(query.EndChange))
        {
            string start = string.IsNullOrWhiteSpace(query.StartChange) ? "1" : query.StartChange;
            string end = string.IsNullOrWhiteSpace(query.EndChange) ? "now" : query.EndChange;
            filespec = $"{filespec}@{start},@{end}";
        }

        return filespec;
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
            PathFragment = NullIfWhiteSpace(query.PathFragment),
            MaxResults = Math.Clamp(query.MaxResults, 1, 5000)
        };
    }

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
        return $"{normalizedRoot}/{pattern}";
    }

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
