using System;

namespace B4U.Models;

/// <summary>
/// Represents a single Swarm HTTP API log entry shown in the command log tool.
/// </summary>
public sealed record SwarmCommandLogEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime StartedAtUtc { get; init; } = DateTime.UtcNow;
    public string Status { get; init; } = "Success";
    public long DurationMs { get; init; }
    public string ServerUrl { get; init; } = string.Empty;
    public string HttpMethod { get; init; } = string.Empty;
    public string RequestPath { get; init; } = string.Empty;
    public string ApiVersion { get; init; } = string.Empty;
    public int? HttpStatusCode { get; init; }
    public bool HasDetail { get; init; }
    public string DetailText { get; init; } = string.Empty;

    /// <summary>
    /// Combined display: "GET reviews/12345"
    /// </summary>
    public string CommandText => $"{HttpMethod} {RequestPath}";

    /// <summary>
    /// Full request URL including server and API version.
    /// </summary>
    public string RequestUrl
    {
        get
        {
            string server = (ServerUrl ?? string.Empty).TrimEnd('/');
            string version = (ApiVersion ?? string.Empty).Trim('/');
            string path = (RequestPath ?? string.Empty).TrimStart('/');

            if (string.IsNullOrWhiteSpace(server))
            {
                return string.Empty;
            }

            if (string.IsNullOrWhiteSpace(version))
            {
                return string.IsNullOrWhiteSpace(path) ? server : $"{server}/{path}";
            }

            return string.IsNullOrWhiteSpace(path)
                ? $"{server}/api/{version}"
                : $"{server}/api/{version}/{path}";
        }
    }

    /// <summary>
    /// Returns true if this request is currently in-flight.
    /// </summary>
    public bool IsRunning => string.Equals(Status, "Running", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the current elapsed time in milliseconds. For running requests, this calculates
    /// the elapsed time since start. For completed requests, returns the stored DurationMs.
    /// </summary>
    public long CurrentElapsedMs => IsRunning
        ? (long)(DateTime.UtcNow - StartedAtUtc).TotalMilliseconds
        : DurationMs;
}
