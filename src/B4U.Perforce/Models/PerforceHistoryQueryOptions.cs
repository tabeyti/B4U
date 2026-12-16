namespace B4U.Perforce.Models;

/// <summary>
/// Options for <c>p4 filelog</c> history queries.
/// </summary>
public sealed record PerforceFileLogQueryOptions(
    int MaxRevisions,
    bool IncludeLongDescriptions = true,
    bool IncludeFileTypes = true,
    bool FollowBranches = false,
    bool ContentHistory = false);

/// <summary>
/// Options for <c>p4 integrated</c> queries.
/// </summary>
public sealed record PerforceIntegratedQueryOptions(
    bool IntoOnly = false,
    int MaxResults = 0);
