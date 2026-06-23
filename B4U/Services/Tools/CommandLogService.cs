using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Tools;

/// <summary>
/// Receives command telemetry from <see cref="PerforceService"/> and exposes
/// bounded command log entries for the command log tool.
/// </summary>
public sealed class CommandLogService : ICommandLogService
{
    private const int MaxEntries = 2000;
    private const int MaxDetailChars = 32_000;

    private readonly object _sync = new();
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly List<CommandLogEntry> _entries = [];
    private int _activeCommandCount;

    public event EventHandler? ActiveCommandsChanged;
    public event EventHandler<CommandLogEntry>? EntryAdded;
    public event EventHandler<CommandLogEntry>? EntryUpdated;
    public event EventHandler? Cleared;

    public int ActiveCommandCount
    {
        get
        {
            lock (_sync)
            {
                return _activeCommandCount;
            }
        }
    }

    public CommandLogService(ILogger logger, PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
        perforceService.CommandStarted += OnCommandStarted;
        perforceService.CommandCompleted += OnCommandCompleted;
    }

    public IReadOnlyList<CommandLogEntry> GetEntriesSnapshot()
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
            activeCountChanged = _activeCommandCount > 0;
            _activeCommandCount = 0;
        }

        if (activeCountChanged)
        {
            ActiveCommandsChanged?.Invoke(this, EventArgs.Empty);
        }

        Cleared?.Invoke(this, EventArgs.Empty);
    }

    public bool RequestCancellation(Guid commandId)
    {
        _logger.Debug("Requesting cancellation for command {CommandId}", commandId);
        return _perforceService.CancelCommand(commandId);
    }

    private void OnCommandStarted(object? sender, PerforceCommandStartedTelemetry telemetry)
    {
        var entry = new CommandLogEntry
        {
            Id = telemetry.CommandId,
            StartedAtUtc = telemetry.StartedAtUtc,
            Status = "Running",
            DurationMs = 0,
            ConnectionKey = telemetry.ConnectionKey,
            CommandGroupId = telemetry.CommandGroupId,
            CommandGroupName = telemetry.CommandGroupName,
            CommandText = telemetry.CommandText,
            HasDetail = true,
            DetailText = BuildRunningDetail(telemetry),
            IsCancellable = telemetry.IsCancellable
        };

        bool activeCountChanged = false;
        lock (_sync)
        {
            _entries.Add(entry);
            _activeCommandCount++;
            activeCountChanged = true;
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveAt(0);
            }
        }

        if (activeCountChanged)
        {
            ActiveCommandsChanged?.Invoke(this, EventArgs.Empty);
        }

        try
        {
            EntryAdded?.Invoke(this, entry);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Command log subscriber threw an exception (start event)");
        }
    }

    private void OnCommandCompleted(object? sender, PerforceCommandTelemetry telemetry)
    {
        string status = ClassifyStatus(telemetry);
        string detail = BuildDetail(telemetry, status);
        var entry = new CommandLogEntry
        {
            Id = telemetry.CommandId,
            StartedAtUtc = telemetry.StartedAtUtc,
            Status = status,
            DurationMs = telemetry.DurationMs,
            ConnectionKey = telemetry.ConnectionKey,
            CommandGroupId = telemetry.CommandGroupId,
            CommandGroupName = telemetry.CommandGroupName,
            CommandText = telemetry.CommandText,
            HasDetail = !string.IsNullOrWhiteSpace(detail),
            DetailText = detail
        };

        bool wasUpdated = false;
        bool activeCountChanged = false;
        lock (_sync)
        {
            int existingIndex = _entries.FindIndex(x => x.Id == telemetry.CommandId);
            if (existingIndex >= 0)
            {
                if (string.Equals(_entries[existingIndex].Status, "Running", StringComparison.OrdinalIgnoreCase)
                    && _activeCommandCount > 0)
                {
                    _activeCommandCount--;
                    activeCountChanged = true;
                }

                _entries[existingIndex] = entry;
                wasUpdated = true;
            }
            else
            {
                _entries.Add(entry);
                if (_entries.Count > MaxEntries)
                {
                    _entries.RemoveAt(0);
                }
            }
        }

        if (activeCountChanged)
        {
            ActiveCommandsChanged?.Invoke(this, EventArgs.Empty);
        }

        try
        {
            if (wasUpdated)
            {
                EntryUpdated?.Invoke(this, entry);
            }
            else
            {
                EntryAdded?.Invoke(this, entry);
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Command log subscriber threw an exception (completed event)");
        }
    }

    private static string BuildRunningDetail(PerforceCommandStartedTelemetry telemetry)
    {
        var builder = new StringBuilder();
        builder.AppendLine(telemetry.CommandText);
        builder.AppendLine("Status: Running");
        builder.AppendLine("Duration: Running...");
        builder.AppendLine($"Connection: {telemetry.ConnectionKey}");
        AppendCommandGroup(builder, telemetry.CommandGroupId, telemetry.CommandGroupName);
        builder.AppendLine($"Transport: {telemetry.Transport}");
        return builder.ToString();
    }

    private static string ClassifyStatus(PerforceCommandTelemetry telemetry)
    {
        if (telemetry.WasCancelled)
        {
            return "Cancelled";
        }

        if (!telemetry.Success)
        {
            return "Error";
        }

        // If a diff, ignore output parsing
        if (telemetry.CommandText.StartsWith("p4 diff", StringComparison.OrdinalIgnoreCase))
        {
            return "Success";
        }

        if (telemetry.WarningMessages.Count > 0)
        {
            return "Warning";
        }

        return "Success";
    }

    private static string BuildDetail(PerforceCommandTelemetry telemetry, string status)
    {
        var builder = new StringBuilder();
        builder.AppendLine(telemetry.CommandText);
        builder.AppendLine($"Status: {status}");
        builder.AppendLine($"Duration: {telemetry.DurationMs} ms");
        builder.AppendLine($"Connection: {telemetry.ConnectionKey}");
        AppendCommandGroup(builder, telemetry.CommandGroupId, telemetry.CommandGroupName);
        builder.AppendLine($"Transport: {telemetry.Transport}");

        if (telemetry.ExitCode.HasValue)
        {
            builder.AppendLine($"ExitCode: {telemetry.ExitCode.Value}");
        }

        if (telemetry.WarningMessages.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("Warnings:");
            foreach (string warning in telemetry.WarningMessages)
            {
                builder.AppendLine(warning);
            }
        }

        if (!string.IsNullOrWhiteSpace(telemetry.ErrorMessage))
        {
            builder.AppendLine();
            builder.AppendLine("Error:");
            builder.AppendLine(telemetry.ErrorMessage);
        }

        if (!string.IsNullOrWhiteSpace(telemetry.Output))
        {
            builder.AppendLine();
            builder.AppendLine("Output:");
            builder.AppendLine(telemetry.Output);
        }

        string detail = builder.ToString();
        if (detail.Length <= MaxDetailChars)
        {
            return detail;
        }

        return $"{detail[..MaxDetailChars]}\n... [detail truncated]";
    }

    private static void AppendCommandGroup(StringBuilder builder, string groupId, string groupName)
    {
        if (string.IsNullOrWhiteSpace(groupId))
        {
            return;
        }

        builder.AppendLine($"CommandGroup: {groupName} ({groupId})");
    }
}
