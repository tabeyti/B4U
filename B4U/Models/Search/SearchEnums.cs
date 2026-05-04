namespace B4U.Models.Search;

/// <summary>
/// Search modes supported by the Search tool.
/// </summary>
public enum SearchMode
{
    /// <summary>
    /// Search Perforce changelists.
    /// </summary>
    Changes
}

/// <summary>
/// Scope used to resolve the primary Perforce filespec.
/// </summary>
public enum SearchScope
{
    /// <summary>
    /// Use the current application selection when available.
    /// </summary>
    CurrentSelection,

    /// <summary>
    /// Use the user-provided depot path.
    /// </summary>
    ExplicitDepotPath,

    /// <summary>
    /// Search the whole depot. Guardrails apply.
    /// </summary>
    EntireDepot
}

/// <summary>
/// Cost classification for a planned search.
/// </summary>
public enum SearchCost
{
    /// <summary>
    /// The query can use exact or tightly bounded Perforce filters.
    /// </summary>
    Fast,

    /// <summary>
    /// The query is bounded but may still return a larger candidate set.
    /// </summary>
    Bounded,

    /// <summary>
    /// The query requires client-side filtering or enrichment over a candidate set.
    /// </summary>
    Expensive,

    /// <summary>
    /// The query is too broad to run without additional bounds.
    /// </summary>
    Blocked
}

/// <summary>
/// Changelist status filter.
/// </summary>
public enum ChangeSearchStatus
{
    /// <summary>
    /// Search submitted changelists.
    /// </summary>
    Submitted,

    /// <summary>
    /// Search pending changelists.
    /// </summary>
    Pending,

    /// <summary>
    /// Search shelved changelists.
    /// </summary>
    Shelved,

    /// <summary>
    /// Search all statuses supported by Perforce for the selected command.
    /// </summary>
    Any
}

/// <summary>
/// Amount of changelist description text requested from Perforce.
/// </summary>
public enum SearchDescriptionMode
{
    /// <summary>
    /// Request short/default description fields.
    /// </summary>
    Short,

    /// <summary>
    /// Request preview-length description fields.
    /// </summary>
    Preview,

    /// <summary>
    /// Request full long descriptions.
    /// </summary>
    Full
}
