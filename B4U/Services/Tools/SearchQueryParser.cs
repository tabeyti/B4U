using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using B4U.Models.Search;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Default parser for Search tool query text.
/// </summary>
public sealed class SearchQueryParser : ISearchQueryParser
{
    private static readonly Regex SingleChangeRegex = new(@"^\d+$", RegexOptions.Compiled);
    private static readonly Regex ChangeRangeRegex = new(@"^(\d+)-(\d+)$", RegexOptions.Compiled);
    private static readonly Regex ChangeListRegex = new(@"^\d+(,\d+)+$", RegexOptions.Compiled);

    /// <inheritdoc />
    public SearchQuery Parse(SearchQuery baseQuery, string? queryText)
    {
        if (string.IsNullOrWhiteSpace(queryText))
        {
            return Normalize(baseQuery);
        }

        var changeIds = new List<string>(baseQuery.ChangeIds);
        string? startChange = baseQuery.StartChange;
        string? endChange = baseQuery.EndChange;
        string? user = baseQuery.User;
        string? client = baseQuery.Client;
        string? description = baseQuery.DescriptionContains;
        string? explicitPath = baseQuery.ExplicitPath;
        string? pathFragment = baseQuery.PathFragment;
        ChangeSearchStatus status = baseQuery.Status;
        SearchScope scope = baseQuery.Scope;

        foreach (string rawToken in Tokenize(queryText))
        {
            string token = rawToken.Trim();
            if (string.IsNullOrWhiteSpace(token))
            {
                continue;
            }

            if (TryApplyFieldToken(token, ref user, ref client, ref status, ref description))
            {
                continue;
            }

            Match rangeMatch = ChangeRangeRegex.Match(token);
            if (rangeMatch.Success)
            {
                startChange = rangeMatch.Groups[1].Value;
                endChange = rangeMatch.Groups[2].Value;
                continue;
            }

            if (ChangeListRegex.IsMatch(token))
            {
                changeIds.AddRange(token.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                continue;
            }

            if (SingleChangeRegex.IsMatch(token))
            {
                changeIds.Add(token);
                continue;
            }

            if (token.StartsWith("//", StringComparison.Ordinal))
            {
                explicitPath = token;
                scope = SearchScope.ExplicitDepotPath;
                continue;
            }

            pathFragment = string.IsNullOrWhiteSpace(pathFragment)
                ? token
                : $"{pathFragment} {token}";
        }

        return Normalize(baseQuery with
        {
            Scope = scope,
            ExplicitPath = explicitPath,
            ChangeIds = changeIds,
            StartChange = startChange,
            EndChange = endChange,
            User = user,
            Client = client,
            Status = status,
            DescriptionContains = description,
            PathFragment = pathFragment
        });
    }

    private static SearchQuery Normalize(SearchQuery query)
    {
        IReadOnlyList<string> ids = query.ChangeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return query with
        {
            ChangeIds = ids,
            ExplicitPath = NullIfWhiteSpace(query.ExplicitPath),
            StartChange = NullIfWhiteSpace(query.StartChange),
            EndChange = NullIfWhiteSpace(query.EndChange),
            User = NullIfWhiteSpace(query.User),
            Client = NullIfWhiteSpace(query.Client),
            DescriptionContains = NullIfWhiteSpace(query.DescriptionContains),
            PathFragment = NullIfWhiteSpace(query.PathFragment),
            MaxResults = Math.Clamp(query.MaxResults, 1, 5000)
        };
    }

    private static bool TryApplyFieldToken(
        string token,
        ref string? user,
        ref string? client,
        ref ChangeSearchStatus status,
        ref string? description)
    {
        int separator = token.IndexOf(':', StringComparison.Ordinal);
        if (separator <= 0)
        {
            return false;
        }

        string key = token[..separator].Trim();
        string value = token[(separator + 1)..].Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        switch (key.ToLowerInvariant())
        {
            case "user":
            case "u":
                user = value;
                return true;
            case "client":
            case "workspace":
            case "c":
                client = value;
                return true;
            case "status":
            case "s":
                status = ParseStatus(value, status);
                return true;
            case "desc":
            case "description":
                description = value;
                return true;
            default:
                return false;
        }
    }

    private static ChangeSearchStatus ParseStatus(string value, ChangeSearchStatus fallback) =>
        value.ToLowerInvariant() switch
        {
            "submitted" => ChangeSearchStatus.Submitted,
            "pending" => ChangeSearchStatus.Pending,
            "shelved" => ChangeSearchStatus.Shelved,
            "any" => ChangeSearchStatus.Any,
            _ => fallback
        };

    private static IEnumerable<string> Tokenize(string queryText) =>
        queryText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
