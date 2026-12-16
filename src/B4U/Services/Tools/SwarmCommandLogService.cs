using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using B4U.Models;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Tools;

/// <summary>
/// Receives Swarm HTTP API telemetry from <see cref="SwarmService"/> and exposes
/// bounded log entries for the command log tool.
/// </summary>
public sealed class SwarmCommandLogService : ISwarmCommandLogService
{
    private const int MaxEntries = 2000;
    private const int MaxDetailChars = 32_000;

    private readonly object _sync = new();
    private readonly ILogger _logger;
    private readonly List<SwarmCommandLogEntry> _entries = [];
    private int _activeRequestCount;

    public event EventHandler? ActiveRequestsChanged;
    public event EventHandler<SwarmCommandLogEntry>? EntryAdded;
    public event EventHandler<SwarmCommandLogEntry>? EntryUpdated;
    public event EventHandler? Cleared;

    public int ActiveRequestCount
    {
        get
        {
            lock (_sync)
            {
                return _activeRequestCount;
            }
        }
    }

    public SwarmCommandLogService(ILogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<SwarmCommandLogEntry> GetEntriesSnapshot()
    {
        lock (_sync)
        {
            return _entries.ToList();
        }
    }

    public void Clear()
    {
        bool activeCountChanged;
        lock (_sync)
        {
            _entries.Clear();
            activeCountChanged = _activeRequestCount > 0;
            _activeRequestCount = 0;
        }

        if (activeCountChanged)
        {
            ActiveRequestsChanged?.Invoke(this, EventArgs.Empty);
        }

        Cleared?.Invoke(this, EventArgs.Empty);
    }

    public Guid RecordRequestStart(string httpMethod, string requestPath, string serverUrl, string apiVersion)
    {
        var entry = new SwarmCommandLogEntry
        {
            StartedAtUtc = DateTime.UtcNow,
            Status = "Running",
            DurationMs = 0,
            ServerUrl = serverUrl,
            HttpMethod = httpMethod,
            RequestPath = requestPath,
            ApiVersion = apiVersion,
            HasDetail = true,
            DetailText = BuildRunningDetail(httpMethod, requestPath, serverUrl)
        };

        lock (_sync)
        {
            _entries.Add(entry);
            _activeRequestCount++;
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveAt(0);
            }
        }

        ActiveRequestsChanged?.Invoke(this, EventArgs.Empty);

        try
        {
            EntryAdded?.Invoke(this, entry);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Swarm command log subscriber threw an exception (start event)");
        }

        return entry.Id;
    }

    public void RecordRequestComplete(Guid requestId, int? httpStatusCode, long durationMs, string? responseBody, string? errorMessage)
    {
        string status = ClassifyStatus(httpStatusCode, errorMessage);
        SwarmCommandLogEntry? original;

        lock (_sync)
        {
            int existingIndex = _entries.FindIndex(x => x.Id == requestId);
            if (existingIndex < 0)
            {
                return;
            }

            original = _entries[existingIndex];
            string detail = BuildCompletedDetail(original, httpStatusCode, durationMs, status, responseBody, errorMessage);

            var updated = original with
            {
                Status = status,
                DurationMs = durationMs,
                HttpStatusCode = httpStatusCode,
                HasDetail = !string.IsNullOrWhiteSpace(detail),
                DetailText = detail
            };

            _entries[existingIndex] = updated;

            if (original.IsRunning && _activeRequestCount > 0)
            {
                _activeRequestCount--;
            }

            original = updated;
        }

        ActiveRequestsChanged?.Invoke(this, EventArgs.Empty);

        try
        {
            EntryUpdated?.Invoke(this, original);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Swarm command log subscriber threw an exception (completed event)");
        }
    }

    private static string BuildRunningDetail(string httpMethod, string requestPath, string serverUrl)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"{httpMethod} {requestPath}");
        builder.AppendLine("Status: Running");
        builder.AppendLine("Duration: Running...");
        builder.AppendLine($"Server: {serverUrl}");
        return builder.ToString();
    }

    private static string ClassifyStatus(int? httpStatusCode, string? errorMessage)
    {
        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            return "Error";
        }

        if (!httpStatusCode.HasValue)
        {
            return "Error";
        }

        return httpStatusCode.Value switch
        {
            >= 200 and < 300 => "Success",
            >= 400 and < 500 => "Warning",
            _ => "Error"
        };
    }

    private static string BuildCompletedDetail(SwarmCommandLogEntry original, int? httpStatusCode, long durationMs, string status, string? responseBody, string? errorMessage)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"{original.HttpMethod} {original.RequestPath}");
        builder.AppendLine($"Status: {status}");
        builder.AppendLine($"HTTP Status: {(httpStatusCode.HasValue ? httpStatusCode.Value.ToString() : "N/A")}");
        builder.AppendLine($"Duration: {durationMs} ms");
        builder.AppendLine($"Server: {original.ServerUrl}");

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            builder.AppendLine();
            builder.AppendLine("Error:");
            builder.AppendLine(errorMessage);
        }

        if (!string.IsNullOrWhiteSpace(responseBody))
        {
            builder.AppendLine();
            builder.AppendLine("Response:");
            builder.AppendLine(responseBody);
        }

        string detail = builder.ToString();
        if (detail.Length <= MaxDetailChars)
        {
            return detail;
        }

        return $"{detail[..MaxDetailChars]}\n... [detail truncated]";
    }
}
