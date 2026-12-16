using System;
using System.Collections.Generic;
using B4U.Models.Swarm;

namespace B4U.Models.CodeReview;

/// <summary>
/// Full review payload for a loaded document.
/// </summary>
public sealed class CodeReviewDetail
{
    public int ReviewId { get; init; }
    public string Author { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public SwarmReviewState State { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime UpdatedUtc { get; init; }
    public string TestStatus { get; init; } = string.Empty;
    public string CommitStatus { get; init; } = string.Empty;
    public int CommentCount { get; init; }

    public IReadOnlyList<int> Changes { get; init; } = [];
    public IReadOnlyList<CodeReviewVersion> Versions { get; init; } = [];
    public IReadOnlyList<CodeReviewParticipant> Participants { get; init; } = [];
    public IReadOnlyList<CodeReviewThread> Threads { get; init; } = [];
    public IReadOnlyList<string> Projects { get; init; } = [];
    public IReadOnlyList<string> Groups { get; init; } = [];
    public CodeReviewTransitions Transitions { get; init; } = new();

    /// <summary>
    /// Aggregated task counts across all comment threads.
    /// </summary>
    public TaskSummary Tasks { get; init; } = TaskSummary.Empty;
}
