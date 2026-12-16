namespace B4U.Perforce.Records;

/// <summary>
/// Result of creating or updating a Perforce form spec.
/// </summary>
public sealed class SpecSaveResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}
