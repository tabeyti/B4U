using System.Threading;
using System;

namespace B4U.Core.Interfaces;

public interface IProgressInstance
{
    /// <summary>
    /// Standard progress instance that takes in a value from 0-1 to update the current
    /// progress instance.
    /// </summary>
    public IProgress<long> StandardProgress { get; }

    /// <summary>
    /// Progress instance that tracks bytes transferred over total bytes.
    /// </summary>
    public IProgress<(long, long)> TransferProgress { get; }

    /// <summary>
    /// Starts the progress with the given title, details, and progress type
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="details">The details</param>
    /// <param name="indeterminate">Is indeterminate</param>
    /// <returns>The cancellation token for this progress.</returns>
    public CancellationToken Start(string title, string details, bool indeterminate = false);


    /// <summary>
    /// Starts the progress with the given title and progress type
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="indeterminate">Is indeterminate</param>
    /// <returns>The cancellation token for this progress.</returns>
    public CancellationToken Start(string title, bool indeterminate = false);

    /// <summary>
    /// Starts an empty progress instance with the given progress type.
    /// </summary>
    /// <param name="indeterminate">Is indeterminate.</param>
    /// <returns>The cancellation token for this progress.</returns>
    public CancellationToken Start(bool indeterminate = false);

    /// <summary>
    /// Stops the progress instance.
    /// </summary>
    public void Stop();
}
