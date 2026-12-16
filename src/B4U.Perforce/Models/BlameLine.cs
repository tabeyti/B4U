namespace B4U.Perforce.Models;

/// <summary>
/// A source line annotated with the changelist that last touched it.
/// </summary>
public sealed class BlameLine
{
    public int LineNumber { get; init; }
    public string Change { get; init; } = string.Empty;
    public string User { get; init; } = string.Empty;
    public DateTime? SubmittedAt { get; init; }
    public string Text { get; init; } = string.Empty;
    public bool IsDeleted { get; init; }
}
