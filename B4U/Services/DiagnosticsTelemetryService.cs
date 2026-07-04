using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading;
using B4U.Configuration;
using B4U.Models;
using B4U.Services.Base;
using ProDiagnostics.Transport;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Bridges lightweight B4U runtime telemetry to ProDiagnostics UDP transport.
/// </summary>
public sealed class DiagnosticsTelemetryService : IDisposable
{
    private const string MeterName = "B4U.Diagnostic.Meter";
    private readonly UserSettings _settings;
    private readonly ILogger _logger;
    private readonly ICommandLogService _commandLogService;
    private readonly ISwarmCommandLogService _swarmCommandLogService;
    private readonly DispatcherLatencyMonitor _dispatcherLatencyMonitor;
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly HashSet<Guid> _recordedPerforceCommands = [];
    private readonly HashSet<Guid> _recordedSwarmRequests = [];
    private readonly Meter _meter = new(MeterName);
    private readonly System.Diagnostics.ActivitySource _activitySource = new("B4U.Diagnostic.Source");
    private readonly Counter<long> _perforceCompleted;
    private readonly Counter<long> _perforceFailed;
    private readonly Histogram<double> _perforceDuration;
    private readonly Counter<long> _swarmCompleted;
    private readonly Counter<long> _swarmFailed;
    private readonly Histogram<double> _swarmDuration;
    private readonly Histogram<double> _dispatcherLatency;
    private readonly Counter<long> _dispatcherLatencyWarnings;
    private readonly Histogram<double> _activePerforceCommands;
    private readonly Histogram<double> _activeSwarmRequests;
    private readonly Histogram<double> _processWorkingSet;
    private readonly Histogram<double> _processThreadCount;
    private DiagnosticsUdpExporter? _exporter;
    private Timer? _runtimeSnapshotTimer;
    private bool _started;
    private bool _disposed;

    /// <summary>
    /// Raised when diagnostics telemetry export starts or stops.
    /// </summary>
    public event EventHandler? StateChanged;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiagnosticsTelemetryService"/> class.
    /// </summary>
    public DiagnosticsTelemetryService(
        UserSettings settings,
        ILogger logger,
        ICommandLogService commandLogService,
        ISwarmCommandLogService swarmCommandLogService,
        DispatcherLatencyMonitor dispatcherLatencyMonitor)
    {
        _settings = settings;
        _logger = logger;
        _commandLogService = commandLogService;
        _swarmCommandLogService = swarmCommandLogService;
        _dispatcherLatencyMonitor = dispatcherLatencyMonitor;
        _perforceCompleted = _meter.CreateCounter<long>(
            "b4u.perforce.commands.completed",
            "{command}",
            "Number of completed Perforce commands.");
        _perforceFailed = _meter.CreateCounter<long>(
            "b4u.perforce.commands.failed",
            "{command}",
            "Number of failed Perforce commands.");
        _perforceDuration = _meter.CreateHistogram<double>(
            "b4u.perforce.commands.duration",
            "ms",
            "Duration of completed Perforce commands.");
        _swarmCompleted = _meter.CreateCounter<long>(
            "b4u.swarm.requests.completed",
            "{request}",
            "Number of completed Swarm HTTP requests.");
        _swarmFailed = _meter.CreateCounter<long>(
            "b4u.swarm.requests.failed",
            "{request}",
            "Number of failed Swarm HTTP requests.");
        _swarmDuration = _meter.CreateHistogram<double>(
            "b4u.swarm.requests.duration",
            "ms",
            "Duration of completed Swarm HTTP requests.");
        _dispatcherLatency = _meter.CreateHistogram<double>(
            "b4u.ui.dispatcher.latency",
            "ms",
            "UI dispatcher probe latency.");
        _dispatcherLatencyWarnings = _meter.CreateCounter<long>(
            "b4u.ui.dispatcher.latency.warnings",
            "{warning}",
            "Number of UI dispatcher latency probes that exceeded the warning threshold.");
        _activePerforceCommands = _meter.CreateHistogram<double>(
            "b4u.perforce.commands.active",
            "{command}",
            "Number of currently running Perforce commands.");
        _activeSwarmRequests = _meter.CreateHistogram<double>(
            "b4u.swarm.requests.active",
            "{request}",
            "Number of currently running Swarm requests.");
        _processWorkingSet = _meter.CreateHistogram<double>(
            "b4u.process.working_set",
            "By",
            "Current process working set.");
        _processThreadCount = _meter.CreateHistogram<double>(
            "b4u.process.threads",
            "{thread}",
            "Current process thread count.");
    }

    /// <summary>
    /// Gets a value indicating whether UDP diagnostics telemetry is currently exporting.
    /// </summary>
    public bool IsRunning => _started;

    /// <summary>
    /// Applies the diagnostics telemetry setting to the running exporter.
    /// </summary>
    /// <param name="enabled">Whether diagnostics telemetry should run.</param>
    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            Start();
            return;
        }

        Stop();
    }

    /// <summary>
    /// Starts diagnostics export when enabled in user settings.
    /// </summary>
    public void Start()
    {
        if (_disposed || _started)
        {
            return;
        }

        if (!_settings.Diagnostics.EnableUdpTelemetry)
        {
            _logger.Information(
                "Diagnostics UDP telemetry is disabled. SettingsFile={SettingsFile}; EnableUdpTelemetry={EnableUdpTelemetry}; UdpHost={UdpHost}; UdpPort={UdpPort}",
                _settings.FilePath,
                _settings.Diagnostics.EnableUdpTelemetry,
                _settings.Diagnostics.UdpHost,
                _settings.Diagnostics.UdpPort);
            return;
        }

        _exporter = new DiagnosticsUdpExporter(new DiagnosticsUdpOptions
        {
            Host = string.IsNullOrWhiteSpace(_settings.Diagnostics.UdpHost)
                ? "127.0.0.1"
                : _settings.Diagnostics.UdpHost,
            Port = _settings.Diagnostics.UdpPort,
            MeterNames = ["B4U.*"],
            ActivitySourceNames = ["B4U.*"]
        });

        _commandLogService.EntryUpdated += OnPerforceEntryUpdated;
        _swarmCommandLogService.EntryUpdated += OnSwarmEntryUpdated;
        _dispatcherLatencyMonitor.LatencySampled += OnDispatcherLatencySampled;
        _exporter.Start();
        _runtimeSnapshotTimer = new Timer(_ => RecordRuntimeSnapshot(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        _started = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
        _logger.Information(
            "Diagnostics UDP telemetry started. SettingsFile={SettingsFile}; Endpoint={Host}:{Port}",
            _settings.FilePath,
            _settings.Diagnostics.UdpHost,
            _settings.Diagnostics.UdpPort);
    }

    /// <summary>
    /// Stops diagnostics export when it is currently running.
    /// </summary>
    public void Stop()
    {
        if (_disposed || !_started)
        {
            return;
        }

        _commandLogService.EntryUpdated -= OnPerforceEntryUpdated;
        _swarmCommandLogService.EntryUpdated -= OnSwarmEntryUpdated;
        _dispatcherLatencyMonitor.LatencySampled -= OnDispatcherLatencySampled;
        _runtimeSnapshotTimer?.Dispose();
        _runtimeSnapshotTimer = null;
        _exporter?.Dispose();
        _exporter = null;
        _recordedPerforceCommands.Clear();
        _recordedSwarmRequests.Clear();
        _started = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
        _logger.Information("Diagnostics UDP telemetry stopped.");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
        _activitySource.Dispose();
        _meter.Dispose();
        _process.Dispose();
    }

    private void OnPerforceEntryUpdated(object? sender, CommandLogEntry entry)
    {
        if (entry == null)
        {
            return;
        }

        if (entry.IsRunning || !_recordedPerforceCommands.Add(entry.Id))
        {
            return;
        }

        TagList tags = default;
        tags.Add("status", entry.Status);
        tags.Add("commandGroup", entry.CommandGroupName);
        using System.Diagnostics.Activity? activity = _activitySource.StartActivity("B4U.Perforce.Command");
        activity?.SetTag("status", entry.Status);
        activity?.SetTag("durationMs", entry.DurationMs);
        activity?.SetTag("commandGroup", entry.CommandGroupName);
        _perforceCompleted.Add(1, tags);
        _perforceDuration.Record(entry.DurationMs, tags);
        if (!string.Equals(entry.Status, "Success", StringComparison.OrdinalIgnoreCase))
        {
            _perforceFailed.Add(1, tags);
        }
    }

    private void OnSwarmEntryUpdated(object? sender, SwarmCommandLogEntry entry)
    {
        if (entry == null)
        {
            return;
        }

        if (entry.IsRunning || !_recordedSwarmRequests.Add(entry.Id))
        {
            return;
        }

        TagList tags = default;
        tags.Add("status", entry.Status);
        tags.Add("method", entry.HttpMethod);
        tags.Add("httpStatus", entry.HttpStatusCode?.ToString() ?? string.Empty);
        using System.Diagnostics.Activity? activity = _activitySource.StartActivity("B4U.Swarm.Request");
        activity?.SetTag("status", entry.Status);
        activity?.SetTag("durationMs", entry.DurationMs);
        activity?.SetTag("method", entry.HttpMethod);
        activity?.SetTag("httpStatus", entry.HttpStatusCode?.ToString() ?? string.Empty);
        _swarmCompleted.Add(1, tags);
        _swarmDuration.Record(entry.DurationMs, tags);
        if (!string.Equals(entry.Status, "Success", StringComparison.OrdinalIgnoreCase))
        {
            _swarmFailed.Add(1, tags);
        }
    }

    private void OnDispatcherLatencySampled(object? sender, DispatcherLatencySample sample)
    {
        TagList tags = default;
        tags.Add("thresholdMs", sample.WarningThresholdMs);
        _dispatcherLatency.Record(sample.LatencyMs, tags);
        if (sample.ExceededThreshold)
        {
            _dispatcherLatencyWarnings.Add(1, tags);
        }
    }

    private void RecordRuntimeSnapshot()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _activePerforceCommands.Record(_commandLogService.ActiveCommandCount);
            _activeSwarmRequests.Record(_swarmCommandLogService.ActiveRequestCount);
            _processWorkingSet.Record(ObserveWorkingSet());
            _processThreadCount.Record(ObserveThreadCount());
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private long ObserveWorkingSet()
    {
        try
        {
            _process.Refresh();
            return _process.WorkingSet64;
        }
        catch (InvalidOperationException)
        {
            return 0;
        }
    }

    private int ObserveThreadCount()
    {
        try
        {
            _process.Refresh();
            return _process.Threads.Count;
        }
        catch (InvalidOperationException)
        {
            return 0;
        }
    }
}
