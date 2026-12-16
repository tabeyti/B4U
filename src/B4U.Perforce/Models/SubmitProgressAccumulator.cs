using System.Threading;

namespace B4U.Perforce.Models;

/// <summary>
/// Thread-safe accumulator for submit progress state.
/// Native callbacks update this from worker threads; UI samples it on a timer.
/// </summary>
public sealed class SubmitProgressAccumulator
{
    private readonly object _lock = new();

    private SubmitPhase _phase = SubmitPhase.Preparing;
    private int _filesTotal;
    private int _filesCompleted;
    private long _bytesTotal;
    private long _bytesTransferred;
    private long _currentFileBytesTotal;
    private long _currentFileBytesTransferred;
    private string? _currentFile;
    private string? _currentAction;
    private long _version;
    private bool _completed;

    /// <summary>
    /// Monotonically increasing version number, incremented on each update.
    /// </summary>
    public long Version => Interlocked.Read(ref _version);

    /// <summary>
    /// Whether the submit operation has completed.
    /// </summary>
    public bool IsCompleted
    {
        get { lock (_lock) return _completed; }
    }

    /// <summary>
    /// Updates the current submit progress snapshot.
    /// </summary>
    public void Update(
        SubmitPhase phase,
        int filesTotal,
        int filesCompleted,
        long bytesTotal,
        long bytesTransferred,
        long currentFileBytesTransferred,
        long currentFileBytesTotal,
        string? currentFile,
        string? currentAction)
    {
        lock (_lock)
        {
            _phase = phase;
            _filesTotal = Math.Max(_filesTotal, filesTotal);
            _filesCompleted = Math.Min(Math.Max(filesCompleted, 0), _filesTotal > 0 ? _filesTotal : int.MaxValue);
            _bytesTotal = bytesTotal;
            _bytesTransferred = bytesTransferred;
            _currentFileBytesTransferred = currentFileBytesTransferred;
            _currentFileBytesTotal = currentFileBytesTotal;
            _currentFile = currentFile;
            _currentAction = currentAction;
            _completed = phase == SubmitPhase.Completed;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Seeds expected file count before native callbacks arrive.
    /// </summary>
    public void SeedTotals(int filesTotal, string? currentAction = null)
    {
        lock (_lock)
        {
            _filesTotal = Math.Max(filesTotal, 0);
            if (!string.IsNullOrWhiteSpace(currentAction))
            {
                _currentAction = currentAction;
            }

            _completed = false;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Marks the submit as completed.
    /// </summary>
    public void MarkCompleted()
    {
        lock (_lock)
        {
            _phase = SubmitPhase.Completed;
            _completed = true;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Returns a snapshot of the accumulated state.
    /// </summary>
    public SubmitProgress GetSnapshot()
    {
        lock (_lock)
        {
            return new SubmitProgress
            {
                Phase = _phase,
                FilesTotal = _filesTotal,
                FilesCompleted = _filesCompleted,
                BytesTotal = _bytesTotal,
                BytesTransferred = _bytesTransferred,
                CurrentFileBytesTransferred = _currentFileBytesTransferred,
                CurrentFileBytesTotal = _currentFileBytesTotal,
                CurrentFile = _currentFile,
                CurrentAction = _currentAction
            };
        }
    }
}
