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
    private static readonly Regex ChangeListRegex = new(@"^\d+(,\d+)+$", RegexOptions.Compiled);

    /// <inheritdoc />
    public SearchQuery Parse(SearchQuery baseQuery, string? queryText)
    {
        if (string.IsNullOrWhiteSpace(queryText))
        {
            return Normalize(baseQuery);
        }

        string normalizedText = queryText.Trim();
        if (SingleChangeRegex.IsMatch(normalizedText))
        {
            return Normalize(baseQuery with { ChangeIds = [normalizedText], DescriptionContains = null });
        }

        if (ChangeListRegex.IsMatch(normalizedText))
        {
            IReadOnlyList<string> changeIds = normalizedText
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            return Normalize(baseQuery with { ChangeIds = changeIds, DescriptionContains = null });
        }

        return Normalize(baseQuery with
        {
            ChangeIds = [],
            DescriptionContains = normalizedText,
            PathFragment = null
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
            ChangedFileContains = NullIfWhiteSpace(query.ChangedFileContains),
            PathFragment = NullIfWhiteSpace(query.PathFragment),
            MaxResults = Math.Clamp(query.MaxResults, 1, 5000)
        };
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
