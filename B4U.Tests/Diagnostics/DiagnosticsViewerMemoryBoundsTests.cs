using B4U.Diagnostics.ViewModels;
using B4U.Diagnostics.Core.Models;
using ProDiagnostics.Transport;

namespace B4U.Tests.Diagnostics;

public sealed class DiagnosticsViewerMemoryBoundsTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void TelemetryRowsSessionsAndMetricPointsRemainBounded()
    {
        using MainWindowViewModel viewModel = new(startListening: false);
        DateTimeOffset timestamp = DateTimeOffset.UtcNow;

        for (int i = 0; i < 72; i++)
        {
            viewModel.ProcessTelemetryPacketForTesting(new TelemetryHello(
                Guid.NewGuid(),
                timestamp.AddMilliseconds(i),
                1000 + i,
                "B4U",
                "B4U",
                "TEST-PC",
                Environment.Version.ToString()));
        }

        for (int i = 0; i < 10_100; i++)
        {
            viewModel.ProcessTelemetryPacketForTesting(CreateMetric(timestamp.AddMilliseconds(100 + i), i));
        }

        Assert.Equal(64, viewModel.Sessions.Count);
        Assert.Equal(10_000, viewModel.TelemetryRows.Count);
        TelemetryMetricCardViewModel card = Assert.Single(
            viewModel.MetricCards,
            metricCard => metricCard.InstrumentName == "b4u.ui.dispatcher.latency");
        Assert.Equal(120, card.Points.Count);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void TelemetryFollowRequestAdvancesWhenRowsArrive()
    {
        using MainWindowViewModel viewModel = new(startListening: false);
        DateTimeOffset timestamp = DateTimeOffset.UtcNow;

        Assert.Equal(0, viewModel.TelemetryScrollRequest);

        viewModel.ProcessTelemetryPacketForTesting(new TelemetryMetric(
            Guid.NewGuid(),
            timestamp,
            "B4U.Diagnostic.Meter",
            "b4u.ui.dispatcher.latency",
            "UI dispatcher latency",
            "ms",
            "ObservableGauge",
            TelemetryMetricValue.FromDouble(42.0),
            []));

        Assert.Equal(1, viewModel.TelemetryScrollRequest);
        Assert.Single(viewModel.TelemetryRows);

        viewModel.ProcessTelemetryPacketForTesting(new TelemetryMetric(
            Guid.NewGuid(),
            timestamp.AddMilliseconds(1),
            "B4U.Diagnostic.Meter",
            "b4u.ui.dispatcher.latency",
            "UI dispatcher latency",
            "ms",
            "ObservableGauge",
            TelemetryMetricValue.FromDouble(43.0),
            []));

        Assert.Equal(2, viewModel.TelemetryScrollRequest);
        Assert.Equal(2, viewModel.TelemetryRows.Count);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void TelemetryFollowRequestCanBeDisabled()
    {
        using MainWindowViewModel viewModel = new(startListening: false);
        DateTimeOffset timestamp = DateTimeOffset.UtcNow;

        viewModel.FollowTelemetry = false;

        viewModel.ProcessTelemetryPacketForTesting(new TelemetryMetric(
            Guid.NewGuid(),
            timestamp,
            "B4U.Diagnostic.Meter",
            "b4u.ui.dispatcher.latency",
            "UI dispatcher latency",
            "ms",
            "ObservableGauge",
            TelemetryMetricValue.FromDouble(42.0),
            []));

        Assert.Equal(0, viewModel.TelemetryScrollRequest);
        Assert.Single(viewModel.TelemetryRows);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void LogFollowMovesSelectionToNewestEntry()
    {
        using MainWindowViewModel viewModel = new(startListening: false);
        DiagnosticLogEntry first = CreateLogEntry(1, "first");
        DiagnosticLogEntry second = CreateLogEntry(2, "second");

        viewModel.ProcessLogEntriesForTesting([first]);
        Assert.Same(first, viewModel.SelectedLogEntry);

        viewModel.ProcessLogEntriesForTesting([first, second]);

        Assert.Same(second, viewModel.SelectedLogEntry);
        Assert.Equal(2, viewModel.SelectedLogScrollRequest);
    }

    private static TelemetryMetric CreateMetric(DateTimeOffset timestamp, double value)
    {
        return new TelemetryMetric(
            Guid.NewGuid(),
            timestamp,
            "B4U.Diagnostic.Meter",
            "b4u.ui.dispatcher.latency",
            "UI dispatcher latency",
            "ms",
            "ObservableGauge",
            TelemetryMetricValue.FromDouble(value),
            []);
    }

    private static DiagnosticLogEntry CreateLogEntry(long sequence, string message)
    {
        return new DiagnosticLogEntry(
            sequence,
            DateTimeOffset.UtcNow,
            DiagnosticLogLevel.Information,
            "Test",
            message,
            message,
            "test.log",
            false);
    }
}
