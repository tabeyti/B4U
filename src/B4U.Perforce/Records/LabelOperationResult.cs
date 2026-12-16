namespace B4U.Perforce.Records;

/// <summary>
/// Represents the outcome of a label mutation command.
/// </summary>
public sealed class LabelOperationResult
{
    public bool Success { get; set; }
    public bool IsPreview { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<string> OutputLines { get; set; } = [];
}
