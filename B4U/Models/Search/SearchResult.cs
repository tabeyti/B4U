using System;
using System.Collections.Generic;
using B4U.Perforce.Records;

namespace B4U.Models.Search;

/// <summary>
/// A changelist search result with lightweight metadata and optional enrichment.
/// </summary>
public sealed class ChangeSearchResult
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeSearchResult"/> class.
    /// </summary>
    /// <param name="changeRecord">The underlying Perforce change record.</param>
    /// <param name="matchSummary">The reason this result matched the query.</param>
    /// <param name="matchingFiles">Files whose depot paths matched the changed-file filter.</param>
    public ChangeSearchResult(
        ChangeRecord changeRecord,
        string matchSummary,
        IReadOnlyList<string>? matchingFiles = null)
    {
        ChangeRecord = changeRecord;
        MatchSummary = matchSummary;
        MatchingFiles = matchingFiles ?? [];
    }

    /// <summary>
    /// Gets the underlying Perforce change record.
    /// </summary>
    public ChangeRecord ChangeRecord { get; }

    /// <summary>
    /// Gets the matching reason.
    /// </summary>
    public string MatchSummary { get; }

    /// <summary>
    /// Gets depot paths that matched the changed-file substring filter.
    /// </summary>
    public IReadOnlyList<string> MatchingFiles { get; }

    /// <summary>
    /// Gets the changelist ID.
    /// </summary>
    public string Change => ChangeRecord.Change;

    /// <summary>
    /// Gets the changelist user.
    /// </summary>
    public string User => ChangeRecord.User;

    /// <summary>
    /// Gets the changelist client.
    /// </summary>
    public string Client => ChangeRecord.Client;

    /// <summary>
    /// Gets the changelist description.
    /// </summary>
    public string Description => ChangeRecord.Desc;

    /// <summary>
    /// Gets the changelist date/time.
    /// </summary>
    public DateTime DateTime => ChangeRecord.DateTime;
}
