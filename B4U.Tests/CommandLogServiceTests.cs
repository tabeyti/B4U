using System;
using System.Reflection;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services;
using B4U.Services.Tools;
using Serilog;
using Xunit;

namespace B4U.Tests;

public sealed class CommandLogServiceTests
{
    private static readonly MethodInfo OnCommandStartedMethod =
        typeof(CommandLogService).GetMethod("OnCommandStarted", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("CommandLogService.OnCommandStarted not found.");

    private static readonly MethodInfo OnCommandCompletedMethod =
        typeof(CommandLogService).GetMethod("OnCommandCompleted", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("CommandLogService.OnCommandCompleted not found.");

    [Fact]
    public void CompletedEntry_DoesNotBecomeWarning_FromKeywordOnlyOutput()
    {
        var logger = new LoggerConfiguration().CreateLogger();
        var perforceService = new PerforceService(logger);
        var service = new CommandLogService(logger, perforceService);
        Guid commandId = Guid.NewGuid();

        InvokeStarted(service, commandId);
        InvokeCompleted(service, new PerforceCommandTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = DateTime.UtcNow,
            DurationMs = 10,
            CommandText = "p4 status C:\\workspace\\...",
            ConnectionKey = "ssl:perforce:1666|me|ws",
            Transport = PerforceCommandTransport.NativeJson,
            Success = true,
            Output = "not actually a warning, just text containing warning"
        });

        CommandLogEntry entry = Assert.Single(service.GetEntriesSnapshot());
        Assert.Equal("Success", entry.Status);
    }

    [Fact]
    public void CompletedEntry_UsesStructuredWarnings_ForWarningStatusAndDetail()
    {
        var logger = new LoggerConfiguration().CreateLogger();
        var perforceService = new PerforceService(logger);
        var service = new CommandLogService(logger, perforceService);
        Guid commandId = Guid.NewGuid();

        InvokeStarted(service, commandId);
        InvokeCompleted(service, new PerforceCommandTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = DateTime.UtcNow,
            DurationMs = 10,
            CommandText = "p4 status C:\\workspace\\...",
            ConnectionKey = "ssl:perforce:1666|me|ws",
            Transport = PerforceCommandTransport.NativeJson,
            Success = true,
            WarningMessages = ["Translation of file content failed near line 1 file C:\\workspace\\broken.rc"]
        });

        CommandLogEntry entry = Assert.Single(service.GetEntriesSnapshot());
        Assert.Equal("Warning", entry.Status);
        Assert.Contains("Warnings:", entry.DetailText, StringComparison.Ordinal);
        Assert.Contains("Translation of file content failed", entry.DetailText, StringComparison.Ordinal);
    }

    private static void InvokeStarted(CommandLogService service, Guid commandId)
    {
        OnCommandStartedMethod.Invoke(service, [null, new PerforceCommandStartedTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = DateTime.UtcNow,
            CommandText = "p4 status C:\\workspace\\...",
            ConnectionKey = "ssl:perforce:1666|me|ws",
            Transport = PerforceCommandTransport.NativeJson,
            IsCancellable = true
        }]);
    }

    private static void InvokeCompleted(CommandLogService service, PerforceCommandTelemetry telemetry)
    {
        OnCommandCompletedMethod.Invoke(service, [null, telemetry]);
    }
}
