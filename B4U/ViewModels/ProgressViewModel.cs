using ReactiveUI;
using System;
using System.Reactive;
using System.Threading;
using ReactiveUI.SourceGenerators;
using B4U.Core.Interfaces;
using B4U.Core.Extensions;

namespace B4U.ViewModels;

public partial class ProgressViewModel : ViewModelBase, IProgressInstance
{
    private const int RefreshMillis = 500;

    /// <summary>
    ///     Flag indicating whether any progress type is active.
    /// </summary>
    [Reactive] private bool _active;

    /// <summary>
    ///     Overall bytes transferred for this progress session.
    /// </summary>
    [Reactive] private long? _bytesTransferred = 0;

    private CancellationTokenSource _cancellationTokenSource;

    /// <summary>
    ///     The current progress details.
    /// </summary>
    [Reactive] private string _details = string.Empty;

    /// <summary>
    ///     String representation of the total ellapsed time since progress started.
    /// </summary>
    [Reactive] private string _elapsedTimeString = string.Empty;

    /// <summary>
    ///     Flag indicating whether this progress is indeterminate.
    /// </summary>
    [Reactive] private bool _indeterminate;

    /// <summary>
    ///     Flag indicating whether the progress was cancelled.
    /// </summary>
    [Reactive] private bool _isCancelled;

    private DateTime _lastUpdateTime = DateTime.MinValue;

    /// <summary>
    ///     The active progress bar value.
    /// </summary>
    [Reactive] private long _progressValue;

    private DateTime _startTime = DateTime.MinValue;

    /// <summary>
    ///     String representation of the time remaining.
    /// </summary>
    [Reactive] private string _timeRemainingString = string.Empty;

    /// <summary>
    ///     The current progress title message.
    /// </summary>
    [Reactive] private string _title = string.Empty;

    /// <summary>
    ///     Flag indicating whether the current status is transferring data. Used for disabling
    ///     download buttons globally.
    /// </summary>
    [Reactive] private bool _transferring;

    public CancellationToken CancellationToken => _cancellationTokenSource.Token;

    /// <summary>
    ///     Flag indicating there is time remaining.
    /// </summary>
    [Reactive] private string _transferString = string.Empty;

    public ProgressViewModel()
    {
        _cancellationTokenSource = new CancellationTokenSource();
        CancelProgressCommand = ReactiveCommand.Create(Cancel);
    }

    public ReactiveCommand<Unit, Unit> CancelProgressCommand { get; }

    public IProgress<long> StandardProgress => new Progress<long>(value =>
    {
        // Only update time properties if a certain amount of time has ellapsed since the last update
        if (_lastUpdateTime != DateTime.MinValue && (DateTime.Now - _lastUpdateTime).TotalSeconds <= 1) return;

        long normalizedValue = Math.Clamp(value, 0, 100);
        ProgressValue = normalizedValue;

        _lastUpdateTime = DateTime.Now;
        var totalElapsedTime = DateTime.Now - _startTime;
        ElapsedTimeString = ((long)totalElapsedTime.TotalMilliseconds).MillisToString();

        if (normalizedValue <= 0)
        {
            TimeRemainingString = string.Empty;
            return;
        }

        // Calculate an estimated remaining time based on the download start and current progress
        var remainingMillis = (long)(totalElapsedTime.TotalMilliseconds / normalizedValue * (100 - normalizedValue));
        TimeRemainingString = remainingMillis.MillisToString();
    });

    public IProgress<(long, long)> TransferProgress => new Progress<(long, long)>(data =>
    {
        long totalBytes = data.Item2;
        if (totalBytes <= 0)
        {
            return;
        }

        long bytesTransferred = Math.Clamp(data.Item1, 0, totalBytes);
        long value = (long)Math.Clamp(bytesTransferred * 100.0 / totalBytes, 0, 100);

        // Only update properties if a certain amount of time has ellapsed since the last update
        if (_lastUpdateTime != DateTime.MinValue &&
            (DateTime.Now - _lastUpdateTime).TotalMilliseconds <= RefreshMillis) return;

        ProgressValue = value;
        BytesTransferred = bytesTransferred;

        // Update total elapsed time
        _lastUpdateTime = DateTime.Now;
        var totalElapsedTime = DateTime.Now - _startTime;
        ElapsedTimeString = ((long)totalElapsedTime.TotalMilliseconds).MillisToString();

        // Calculate transfer speed and total bytes transferred
        long transferSpeedBytes = 0;
        if (totalElapsedTime.TotalSeconds > 0)
        {
            transferSpeedBytes = (long)Math.Clamp(bytesTransferred / totalElapsedTime.TotalSeconds, 0, long.MaxValue);
        }
        var transferSpeedStr = $"{transferSpeedBytes.BytesToString()}/s";
        var bytesTransferredStr = $"{BytesTransferred.BytesToString()} of {totalBytes.BytesToString()}";
        TransferString = $"{transferSpeedStr} - {bytesTransferredStr}";

        // Calculate an estimated remaining time based on the download start and current progress
        if (value <= 0)
        {
            TimeRemainingString = string.Empty;
            return;
        }

        var remainingMillis = (long)(totalElapsedTime.TotalMilliseconds / value * (100 - value));
        TimeRemainingString = remainingMillis.MillisToString();
    });

    /// <summary>
    ///     If present, cancels the active cancellation source.
    /// </summary>
    private void Cancel()
    {
        IsCancelled = true;
        _cancellationTokenSource.Cancel();
        Stop();
    }

    public CancellationToken Start(string title, string details, bool indeterminate = false)
    {
        Title = title;
        Details = details;
        return Start(indeterminate);
    }

    public CancellationToken Start(string title, bool indeterminate = false)
    {
        Title = title;
        return Start(indeterminate);
    }

    public CancellationToken Start(bool indeterminate = false)
    {
        if (Active) return _cancellationTokenSource.Token;

        Active = true;
        Indeterminate = indeterminate;
        Transferring = !indeterminate;

        _startTime = DateTime.Now;
        _lastUpdateTime = DateTime.Now;

        _cancellationTokenSource = new CancellationTokenSource();
        return _cancellationTokenSource.Token;
    }

    public void Stop()
    {
        _startTime = DateTime.MinValue;
        _lastUpdateTime = DateTime.MinValue;
        Active = false;
        Indeterminate = false;
        Transferring = false;
        ProgressValue = 0;
        BytesTransferred = 0;
        ElapsedTimeString = ((long)0).MillisToString();
        TransferString = Title = Details = string.Empty;
    }
}
