namespace B4U.Perforce.Models;

/// <summary>
/// Progress information during submit operations.
/// </summary>
public sealed class SubmitProgress
{
    /// <summary>
    /// Current submit phase.
    /// </summary>
    public SubmitPhase Phase { get; init; }

    /// <summary>
    /// Total files reported for this submit, when known.
    /// </summary>
    public int FilesTotal { get; init; }

    /// <summary>
    /// Files completed or transferred so far.
    /// </summary>
    public int FilesCompleted { get; init; }

    /// <summary>
    /// Total bytes to transfer, when known.
    /// </summary>
    public long BytesTotal { get; init; }

    /// <summary>
    /// Bytes transferred so far.
    /// </summary>
    public long BytesTransferred { get; init; }

    /// <summary>
    /// Current file transfer total, when known.
    /// </summary>
    public long CurrentFileBytesTotal { get; init; }

    /// <summary>
    /// Current file transfer progress, when known.
    /// </summary>
    public long CurrentFileBytesTransferred { get; init; }

    /// <summary>
    /// Current file or progress target.
    /// </summary>
    public string? CurrentFile { get; init; }

    /// <summary>
    /// Current Perforce progress description.
    /// </summary>
    public string? CurrentAction { get; init; }
}

/// <summary>
/// Phases of a submit operation.
/// </summary>
public enum SubmitPhase
{
    /// <summary>
    /// Submit is being prepared or validated by Perforce.
    /// </summary>
    Preparing,

    /// <summary>
    /// File content is being transferred to the server.
    /// </summary>
    Transferring,

    /// <summary>
    /// Server-side submit/commit work is in progress.
    /// </summary>
    Committing,

    /// <summary>
    /// Submit completed.
    /// </summary>
    Completed
}
