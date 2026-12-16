namespace B4U.Perforce.Models;

/// <summary>
/// Result returned from a numbered changelist submit operation.
/// </summary>
public sealed class SubmitResult
{
    /// <summary>
    /// True when Perforce reported a successful submit.
    /// </summary>
    public bool Success { get; init; }

    /// <summary>
    /// The submitted changelist number, when it can be determined from command output.
    /// </summary>
    public string? SubmittedChangeId { get; init; }

    /// <summary>
    /// Human-readable result message.
    /// </summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>
    /// Raw native command output, retained for diagnostics.
    /// </summary>
    public string RawOutput { get; init; } = string.Empty;
}
