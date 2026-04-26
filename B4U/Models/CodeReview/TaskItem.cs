namespace B4U.Models.CodeReview;

/// <summary>
/// A flattened view of a single task comment for display in the task list.
/// Combines the comment data with the thread's file/line context.
/// </summary>
public sealed class TaskItem
{
    /// <summary>The underlying comment that is a task.</summary>
    public CodeReviewComment Comment { get; init; } = null!;

    /// <summary>The thread this task belongs to.</summary>
    public CodeReviewThread Thread { get; init; } = null!;

    /// <summary>File path (null for review-level tasks).</summary>
    public string? FilePath => Thread.FilePath;

    /// <summary>Right-side line number (null if not a line comment).</summary>
    public int? RightLine => Thread.RightLine;

    /// <summary>Whether this task is anchored to a file.</summary>
    public bool IsFileAnchored => FilePath != null;

    /// <summary>Short file name for display.</summary>
    public string FileLabel
    {
        get
        {
            if (FilePath == null) return "Review";
            int lastSlash = FilePath.LastIndexOf('/');
            return lastSlash >= 0 ? FilePath[(lastSlash + 1)..] : FilePath;
        }
    }

    /// <summary>Location label like "file.cs:42" or "Review".</summary>
    public string LocationLabel => RightLine.HasValue
        ? $"{FileLabel}:{RightLine.Value}"
        : FileLabel;

    /// <summary>Current task state of the comment.</summary>
    public CommentTaskState TaskState => Comment.TaskState;

    /// <summary>Display label for the current state.</summary>
    public string StateLabel => TaskState switch
    {
        CommentTaskState.Open => "Open",
        CommentTaskState.Addressed => "Addressed",
        CommentTaskState.Verified => "Verified",
        _ => "Comment"
    };
}
