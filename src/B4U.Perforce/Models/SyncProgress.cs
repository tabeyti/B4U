namespace B4U.Perforce.Models;

/// <summary>
/// Progress information during sync operations.
/// </summary>
public class SyncProgress
{
    public SyncPhase Phase { get; set; }
    public int FilesTotal { get; set; }
    public int FilesCompleted { get; set; }
    public long BytesTotal { get; set; }
    public long BytesTransferred { get; set; }
    public long CurrentFileBytesTotal { get; set; }
    public long CurrentFileBytesTransferred { get; set; }
    public string? CurrentFile { get; set; }
    public string? CurrentAction { get; set; }
}

/// <summary>
/// Phases of a sync operation.
/// </summary>
public enum SyncPhase
{
    /// <summary>
    /// Initial table scan / preview phase.
    /// </summary>
    Scanning,

    /// <summary>
    /// Removing files to be replaced.
    /// </summary>
    Deleting,

    /// <summary>
    /// Copying files from server.
    /// </summary>
    Transferring,

    /// <summary>
    /// Operation completed.
    /// </summary>
    Completed
}
