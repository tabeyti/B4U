using System;
using B4U.Models.Swarm;

namespace B4U.Models.CodeReview;

/// <summary>
/// Lightweight row data for review listing views.
/// </summary>
public sealed class CodeReviewSummary
{
    public int ReviewId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Author { get; init; } = string.Empty;
    public SwarmReviewState State { get; init; }
    public DateTime UpdatedUtc { get; init; }
    public DateTime CreatedUtc { get; init; }
    public int CommentCount { get; init; }
    public int UpVotes { get; init; }
    public int DownVotes { get; init; }
    public int ComplexityScore { get; init; }
    public int FilesModified { get; init; }
    public string TestStatus { get; init; } = string.Empty;
    public bool Pending { get; init; }
}
