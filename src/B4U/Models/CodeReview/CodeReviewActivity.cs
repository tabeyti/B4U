using System;

namespace B4U.Models.CodeReview;

/// <summary>
/// A single activity feed entry (type, user, timestamp, description).
/// </summary>
public sealed class CodeReviewActivity
{
    public int ActivityId { get; init; }
    public string Type { get; init; } = string.Empty;
    public string User { get; init; } = string.Empty;
    public DateTime TimestampUtc { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string Target { get; init; } = string.Empty;
    public int? CommentId { get; init; }
    public string FilePath { get; init; } = string.Empty;
    public string TargetLabel => string.IsNullOrWhiteSpace(FilePath) ? Target : FilePath;
    public bool HasNavigableTarget => CommentId.HasValue || !string.IsNullOrWhiteSpace(FilePath);
}
