using System.Threading;

namespace B4U.Perforce.Models;

/// <summary>
/// Thread-safe accumulator for reconcile preview progress state.
/// Native callbacks update this from worker threads while the UI samples snapshots on a timer.
/// </summary>
public sealed class ReconcilePreviewProgressAccumulator
{
    private readonly object _lock = new();

    private ReconcilePreviewPhase _phase = ReconcilePreviewPhase.Scanning;
    private int _itemsTotal;
    private int _itemsCompleted;
    private string? _description;
    private long _version;
    private bool _completed;

    /// <summary>
    /// Monotonically increasing version number, incremented on each update.
    /// </summary>
    public long Version => Interlocked.Read(ref _version);

    /// <summary>
    /// Gets a value indicating whether the preview scan has completed.
    /// </summary>
    public bool IsCompleted
    {
        get { lock (_lock) return _completed; }
    }

    /// <summary>
    /// Updates the accumulator with the current progress state.
    /// </summary>
    public void Update(
        ReconcilePreviewPhase phase,
        int itemsTotal,
        int itemsCompleted,
        string? description)
    {
        lock (_lock)
        {
            _phase = phase;
            _itemsTotal = itemsTotal;
            _itemsCompleted = itemsCompleted;
            _description = description;
            _completed = phase == ReconcilePreviewPhase.Completed;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Marks the preview scan as completed.
    /// </summary>
    public void MarkCompleted()
    {
        lock (_lock)
        {
            _phase = ReconcilePreviewPhase.Completed;
            _completed = true;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Returns a snapshot of the latest progress state.
    /// </summary>
    public ReconcilePreviewProgress GetSnapshot()
    {
        lock (_lock)
        {
            return new ReconcilePreviewProgress
            {
                Phase = _phase,
                ItemsTotal = _itemsTotal,
                ItemsCompleted = _itemsCompleted,
                Description = _description
            };
        }
    }
}
