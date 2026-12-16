namespace B4U.Perforce.Records;

/// <summary>
/// Generic result for command-backed stream actions that are not parsed into records.
/// </summary>
public sealed class StreamCommandResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}
