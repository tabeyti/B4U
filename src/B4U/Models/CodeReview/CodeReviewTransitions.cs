using System.Collections.Generic;

namespace B4U.Models.CodeReview;

/// <summary>
/// Allowed state transitions for the current user.
/// </summary>
public sealed class CodeReviewTransitions
{
    public bool CanApprove { get; init; }
    public bool CanReject { get; init; }
    public bool CanNeedsRevision { get; init; }
    public bool CanArchive { get; init; }
    public bool CanCommit { get; init; }

    /// <summary>
    /// Reasons why approval may be blocked.
    /// </summary>
    public IReadOnlyList<CodeReviewBlockedItem> ApprovalBlockers { get; init; } = [];
}

/// <summary>
/// Why approval is blocked (type + description).
/// </summary>
public sealed class CodeReviewBlockedItem
{
    public string Type { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
}
