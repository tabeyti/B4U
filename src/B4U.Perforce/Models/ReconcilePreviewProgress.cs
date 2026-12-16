namespace B4U.Perforce.Models;

/// <summary>
/// Progress information reported while scanning reconcile preview results.
/// </summary>
public sealed class ReconcilePreviewProgress
{
    public ReconcilePreviewPhase Phase { get; set; }
    public int ItemsTotal { get; set; }
    public int ItemsCompleted { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// High-level phases of the reconcile preview scan.
/// </summary>
public enum ReconcilePreviewPhase
{
    /// <summary>
    /// Initial workspace scan.
    /// </summary>
    Scanning,

    /// <summary>
    /// Reconciling adds, edits, or deletes.
    /// </summary>
    Reconciling,

    /// <summary>
    /// Matching potential moves.
    /// </summary>
    Matching,

    /// <summary>
    /// Preview scan completed.
    /// </summary>
    Completed
}
