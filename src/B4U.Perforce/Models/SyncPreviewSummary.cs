using B4U.Perforce.Records;

namespace B4U.Perforce.Models;

/// <summary>
/// Aggregate summary of a sync preview plan.
/// </summary>
public sealed class SyncPreviewSummary
{
    /// <summary>
    /// Total number of preview rows.
    /// </summary>
    public int TotalFiles { get; init; }

    /// <summary>
    /// Number of files that will transfer content.
    /// </summary>
    public int TransferFiles { get; init; }

    /// <summary>
    /// Number of files that will be deleted locally.
    /// </summary>
    public int DeleteFiles { get; init; }

    /// <summary>
    /// Sum of transfer bytes for transfer-like preview actions.
    /// </summary>
    public long TotalTransferBytes { get; init; }

    /// <summary>
    /// Raw preview rows.
    /// </summary>
    public IReadOnlyList<SyncRecord> Records { get; init; } = [];
}
