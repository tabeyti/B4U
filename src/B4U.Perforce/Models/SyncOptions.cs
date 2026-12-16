namespace B4U.Perforce.Models;

/// <summary>
/// Options for sync operations.
/// </summary>
public class SyncOptions
{
    /// <summary>
    /// Force sync even if file already at specified revision (-f flag).
    /// </summary>
    public bool Force { get; set; }

    /// <summary>
    /// Safe update - don't overwrite files changed without checkout (-s flag).
    /// </summary>
    public bool SafeUpdate { get; set; }

    /// <summary>
    /// Only sync files listed in the specified changelist.
    /// When set, the sync will filter to only files that were part of this changelist.
    /// </summary>
    public string? ChangelistFilter { get; set; }

    /// <summary>
    /// Preview only - don't actually sync files (-n flag).
    /// </summary>
    public bool Preview { get; set; }
}
