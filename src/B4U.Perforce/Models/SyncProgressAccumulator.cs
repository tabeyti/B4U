using System.Threading;

namespace B4U.Perforce.Models;

/// <summary>
/// Thread-safe accumulator for sync progress state.
/// Native callbacks update this from worker threads; UI samples it on a timer.
/// This avoids flooding the UI thread with Progress&lt;T&gt; marshaled callbacks.
/// </summary>
public sealed class SyncProgressAccumulator
{
    private readonly object _lock = new();

    private SyncPhase _phase = SyncPhase.Scanning;
    private int _filesTotal;
    private int _filesCompleted;
    private long _bytesTotal;
    private long _bytesTransferred;
    private long _currentFileBytesTotal;
    private long _currentFileBytesTransferred;
    private string? _currentFile;
    private string? _currentAction;
    private int _deletesCompleted;
    private long _version;
    private bool _completed;

    /// <summary>
    /// Monotonically increasing version number, incremented on each update.
    /// UI can use this to detect if state changed since last sample.
    /// </summary>
    public long Version => Interlocked.Read(ref _version);

    /// <summary>
    /// Whether the sync operation has completed.
    /// </summary>
    public bool IsCompleted
    {
        get { lock (_lock) return _completed; }
    }

    /// <summary>
    /// Update progress from a native callback. Called from worker thread.
    /// </summary>
    public void Update(
        SyncPhase phase,
        int filesTotal,
        int filesCompleted,
        long bytesTotal,
        long bytesTransferred,
        long currentFileBytesTransferred,
        long currentFileBytesTotal,
        string? currentFile,
        string? currentAction,
        int deletesCompleted)
    {
        lock (_lock)
        {
            _phase = phase;
            _filesTotal = filesTotal;
            _filesCompleted = filesCompleted;
            _bytesTotal = bytesTotal;
            _bytesTransferred = bytesTransferred;
            _currentFileBytesTransferred = currentFileBytesTransferred;
            _currentFileBytesTotal = currentFileBytesTotal;
            _currentFile = currentFile;
            _currentAction = currentAction;
            _deletesCompleted = deletesCompleted;
            _completed = phase == SyncPhase.Completed;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Seed operation totals from preview before live callbacks arrive.
    /// </summary>
    /// <param name="filesTotal">Planned file count.</param>
    /// <param name="bytesTotal">Planned transfer bytes.</param>
    /// <param name="currentAction">Optional status text to expose immediately.</param>
    public void SeedTotals(int filesTotal, long bytesTotal, string? currentAction = null)
    {
        lock (_lock)
        {
            _filesTotal = Math.Max(filesTotal, 0);
            _bytesTotal = Math.Max(bytesTotal, 0);

            if (!string.IsNullOrWhiteSpace(currentAction))
            {
                _currentAction = currentAction;
            }

            _completed = false;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Mark the operation as completed.
    /// </summary>
    public void MarkCompleted()
    {
        lock (_lock)
        {
            _phase = SyncPhase.Completed;
            if (_filesTotal > 0 && _filesCompleted < _filesTotal)
            {
                _filesCompleted = _filesTotal;
            }

            if (_bytesTotal > 0 && _bytesTransferred < _bytesTotal)
            {
                _bytesTransferred = _bytesTotal;
            }

            _completed = true;
        }

        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Take a snapshot of current progress state. Called from UI timer.
    /// </summary>
    public SyncProgress GetSnapshot()
    {
        lock (_lock)
        {
            return new SyncProgress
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

    /// <summary>
    /// Reset the accumulator for a new sync operation.
    /// </summary>
    public void Reset()
    {
        lock (_lock)
        {
            _phase = SyncPhase.Scanning;
            _filesTotal = 0;
            _filesCompleted = 0;
            _bytesTotal = 0;
            _bytesTransferred = 0;
            _currentFileBytesTransferred = 0;
            _currentFileBytesTotal = 0;
            _currentFile = null;
            _currentAction = null;
            _deletesCompleted = 0;
            _completed = false;
        }

        Interlocked.Increment(ref _version);
    }
}
