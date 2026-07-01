using Avalonia.Threading;
using Serilog;
using System;
using System.Diagnostics;

namespace B4U.Services;

/// <summary>
/// Lightweight diagnostic service that periodically probes UI thread dispatcher
/// responsiveness. Logs warnings when dispatch latency exceeds the configured
/// threshold, helping identify periods of UI thread congestion that cause
/// animation hitching and input lag.
/// 
/// Register as a singleton and call <see cref="Start"/> after the application
/// shell is ready. Safe to leave running in production at the default 500 ms
/// probe interval — overhead is negligible.
/// </summary>
public sealed class DispatcherLatencyMonitor : IDisposable
{
    private const int DefaultProbeIntervalMs = 500;
    private const int DefaultWarningThresholdMs = 32; // ~2 frames at 60 fps

    private readonly ILogger _logger;
    private readonly int _probeIntervalMs;
    private readonly int _warningThresholdMs;
    private readonly DispatcherTimer _probeTimer;
    private readonly Stopwatch _probeSw = new();
    private bool _disposed;

    /// <summary>
    /// Raised whenever a dispatcher probe completes.
    /// </summary>
    public event EventHandler<DispatcherLatencySample>? LatencySampled;

    public DispatcherLatencyMonitor(
        ILogger logger,
        int probeIntervalMs = DefaultProbeIntervalMs,
        int warningThresholdMs = DefaultWarningThresholdMs)
    {
        _logger = logger;
        _probeIntervalMs = probeIntervalMs;
        _warningThresholdMs = warningThresholdMs;

        _probeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(_probeIntervalMs) };
        _probeTimer.Tick += OnProbeTick;
    }

    public void Start()
    {
        if (!_probeTimer.IsEnabled)
        {
            _logger.Information("[Perf] DispatcherLatencyMonitor started (probe={ProbeMs}ms, warn={WarnMs}ms)",
                _probeIntervalMs, _warningThresholdMs);
            _probeTimer.Start();
        }
    }

    public void Stop()
    {
        if (_probeTimer.IsEnabled)
        {
            _probeTimer.Stop();
            _logger.Information("[Perf] DispatcherLatencyMonitor stopped");
        }
    }

    private void OnProbeTick(object? sender, EventArgs e)
    {
        // Post a low-priority callback and measure how long until it executes.
        // Large latency means the UI thread is congested with higher-priority work.
        _probeSw.Restart();
        Dispatcher.UIThread.Post(OnProbeExecuted, DispatcherPriority.Background);
    }

    private void OnProbeExecuted()
    {
        _probeSw.Stop();
        long latencyMs = _probeSw.ElapsedMilliseconds;
        bool exceededThreshold = latencyMs >= _warningThresholdMs;

        LatencySampled?.Invoke(
            this,
            new DispatcherLatencySample(latencyMs, _warningThresholdMs, exceededThreshold));

        if (exceededThreshold)
        {
            _logger.Warning("[Perf] UI thread dispatch latency: {LatencyMs}ms (threshold: {ThresholdMs}ms)",
                latencyMs, _warningThresholdMs);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }
}

/// <summary>
/// Represents one UI dispatcher latency probe result.
/// </summary>
public sealed record DispatcherLatencySample(long LatencyMs, long WarningThresholdMs, bool ExceededThreshold);
