namespace B4U.Perforce.Models;

/// <summary>
/// Submitted changelist metadata displayed by the Blame tool.
/// </summary>
public sealed class BlameChangeMetadata
{
    public string Change { get; init; } = string.Empty;
    public string User { get; init; } = string.Empty;
    public string Client { get; init; } = string.Empty;
    public DateTime? SubmittedAt { get; init; }
    public string Description { get; init; } = string.Empty;
}
