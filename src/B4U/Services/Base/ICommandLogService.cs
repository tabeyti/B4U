using B4U.Models;
using System;
using System.Collections.Generic;

namespace B4U.Services.Base;

/// <summary>
/// Stores and publishes Perforce command log entries for UI tools.
/// </summary>
public interface ICommandLogService
{
    /// <summary>
    /// Raised when the count of active running commands changes.
    /// </summary>
    event EventHandler? ActiveCommandsChanged;

    /// <summary>
    /// Raised when a new command log entry is added.
    /// </summary>
    event EventHandler<CommandLogEntry>? EntryAdded;

    /// <summary>
    /// Raised when an existing command log entry is updated in place.
    /// </summary>
    event EventHandler<CommandLogEntry>? EntryUpdated;

    /// <summary>
    /// Raised when all command log entries are cleared.
    /// </summary>
    event EventHandler? Cleared;

    /// <summary>
    /// Returns a point-in-time snapshot of current entries.
    /// </summary>
    IReadOnlyList<CommandLogEntry> GetEntriesSnapshot();

    /// <summary>
    /// Gets the number of commands currently running.
    /// </summary>
    int ActiveCommandCount { get; }

    /// <summary>
    /// Clears all current command log entries.
    /// </summary>
    void Clear();

    /// <summary>
    /// Requests cancellation of a running command by its ID.
    /// </summary>
    /// <param name="commandId">The ID of the command to cancel.</param>
    /// <returns>True if cancellation was requested successfully; false if command not found or not cancellable.</returns>
    bool RequestCancellation(Guid commandId);
}
