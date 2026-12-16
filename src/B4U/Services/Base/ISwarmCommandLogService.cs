using B4U.Models;
using System;
using System.Collections.Generic;

namespace B4U.Services.Base;

/// <summary>
/// Stores and publishes Swarm HTTP API log entries for the command log tool.
/// </summary>
public interface ISwarmCommandLogService
{
    /// <summary>
    /// Raised when the count of active running requests changes.
    /// </summary>
    event EventHandler? ActiveRequestsChanged;

    /// <summary>
    /// Raised when a new log entry is added.
    /// </summary>
    event EventHandler<SwarmCommandLogEntry>? EntryAdded;

    /// <summary>
    /// Raised when an existing log entry is updated in place.
    /// </summary>
    event EventHandler<SwarmCommandLogEntry>? EntryUpdated;

    /// <summary>
    /// Raised when all entries are cleared.
    /// </summary>
    event EventHandler? Cleared;

    /// <summary>
    /// Returns a point-in-time snapshot of current entries.
    /// </summary>
    IReadOnlyList<SwarmCommandLogEntry> GetEntriesSnapshot();

    /// <summary>
    /// Gets the number of requests currently in-flight.
    /// </summary>
    int ActiveRequestCount { get; }

    /// <summary>
    /// Clears all current log entries.
    /// </summary>
    void Clear();

    /// <summary>
    /// Records the start of a Swarm HTTP request. Returns the entry ID.
    /// </summary>
    Guid RecordRequestStart(string httpMethod, string requestPath, string serverUrl, string apiVersion);

    /// <summary>
    /// Records the completion of a Swarm HTTP request.
    /// </summary>
    void RecordRequestComplete(Guid requestId, int? httpStatusCode, long durationMs, string? responseBody, string? errorMessage);
}
