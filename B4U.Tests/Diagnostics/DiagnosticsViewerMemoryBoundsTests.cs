using B4U.Diagnostics.ViewModels;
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
}
