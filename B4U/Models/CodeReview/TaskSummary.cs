namespace B4U.Models.CodeReview;

/// <summary>
/// Aggregated task counts across all comment threads in a review.
/// Tasks are comments with a <see cref="CommentTaskState"/> other than <see cref="CommentTaskState.Comment"/>.
/// </summary>
public sealed class TaskSummary
{
    /// <summary>Total number of task comments (Open + Addressed + Verified).</summary>
    public int Total { get; init; }

    /// <summary>Tasks in the Open state — needing attention.</summary>
    public int Open { get; init; }

    /// <summary>Tasks marked as Addressed by the author.</summary>
    public int Addressed { get; init; }

    /// <summary>Tasks verified as resolved by a reviewer.</summary>
    public int Verified { get; init; }

    /// <summary>Number of resolved tasks (Addressed + Verified).</summary>
    public int Resolved => Addressed + Verified;

    /// <summary>Whether there are any tasks at all.</summary>
    public bool HasTasks => Total > 0;

    /// <summary>Whether all tasks are resolved (Addressed or Verified).</summary>
    public bool AllResolved => HasTasks && Open == 0;

    /// <summary>Progress ratio from 0.0 to 1.0 for binding to a progress bar.</summary>
    public double Progress => Total > 0 ? (double)Resolved / Total : 0.0;

    /// <summary>Display string like "3/5 resolved".</summary>
    public string ProgressLabel => HasTasks ? $"{Resolved}/{Total} resolved" : "No tasks";

    public static TaskSummary Empty { get; } = new() { Total = 0, Open = 0, Addressed = 0, Verified = 0 };
}
