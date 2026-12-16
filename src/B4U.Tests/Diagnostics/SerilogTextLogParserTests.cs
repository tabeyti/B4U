using B4U.Diagnostics.Core.Models;
using B4U.Diagnostics.Core.Services;

namespace B4U.Tests.Diagnostics;

public sealed class SerilogTextLogParserTests
{
    [Fact]
    public void ParseLine_ParsesCurrentB4USerilogFormat()
    {
        SerilogTextLogParser parser = new();

        DiagnosticLogEntry entry = parser.ParseLine(
            1,
            "2026-06-30 10:15:24.123 [WRN] B4U.Services.DispatcherLatencyMonitor - [Perf] UI thread dispatch latency: 75ms (threshold: 32ms)",
            "log.txt");

        Assert.Equal(1, entry.Sequence);
        Assert.Equal(DiagnosticLogLevel.Warning, entry.Level);
        Assert.Equal("B4U.Services.DispatcherLatencyMonitor", entry.SourceContext);
        Assert.Equal("[Perf] UI thread dispatch latency: 75ms (threshold: 32ms)", entry.Message);
        Assert.False(entry.IsContinuation);
        Assert.NotNull(entry.Timestamp);
    }

    [Fact]
    public void ParseLine_TreatsExceptionContinuationAsRawText()
    {
        SerilogTextLogParser parser = new();

        DiagnosticLogEntry entry = parser.ParseLine(2, "System.InvalidOperationException: boom", "log.txt");

        Assert.Equal(DiagnosticLogLevel.Unknown, entry.Level);
        Assert.True(entry.IsContinuation);
        Assert.Equal("System.InvalidOperationException: boom", entry.RawText);
    }
}
