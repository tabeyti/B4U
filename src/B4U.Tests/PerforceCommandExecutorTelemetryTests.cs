using System.Text.Json;
using B4U.Perforce.Execution;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using Serilog;

namespace B4U.Tests;

public sealed class PerforceCommandExecutorTelemetryTests
{
    private static readonly PerforceConnectionSettings Connection = new()
    {
        Port = "ssl:perforce:1666",
        User = "test-user",
        Client = "test-client"
    };

    [Fact]
    public async Task ExecuteAsync_EmitsStartedAndCompleted_OnSuccess()
    {
        var started = new List<PerforceCommandStartedTelemetry>();
        var completed = new List<PerforceCommandTelemetry>();
        var inner = new FakeExecutor
        {
            Result = new PerforceCommandResult
            {
                Success = true,
                Output = "{\"ok\":true}"
            }
        };

        var executor = CreateTelemetryExecutor(inner, started, completed);
        var request = CreateRequest(PerforceCommandTransport.CliJson, PerforceCommandOutputMode.TaggedJson);

        PerforceCommandResult result = await executor.ExecuteAsync(request);

        Assert.True(result.Success);
        PerforceCommandStartedTelemetry start = Assert.Single(started);
        Assert.Equal(request.CommandId, start.CommandId);
        Assert.Equal("p4 files //depot/... -P ***", start.CommandText);

        PerforceCommandTelemetry done = Assert.Single(completed);
        Assert.Equal(request.CommandId, done.CommandId);
        Assert.True(done.Success);
        Assert.False(done.WasCancelled);
        Assert.Equal("{\"ok\":true}", done.Output);
        Assert.Null(done.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteAsync_EmitsCompleted_OnFailureResult()
    {
        var started = new List<PerforceCommandStartedTelemetry>();
        var completed = new List<PerforceCommandTelemetry>();
        var inner = new FakeExecutor
        {
            Result = new PerforceCommandResult
            {
                Success = false,
                ErrorOutput = "boom"
            }
        };

        var executor = CreateTelemetryExecutor(inner, started, completed);
        var request = CreateRequest(PerforceCommandTransport.NativeJson, PerforceCommandOutputMode.TaggedJson);

        PerforceCommandResult result = await executor.ExecuteAsync(request);

        Assert.False(result.Success);
        Assert.Single(started);
        PerforceCommandTelemetry done = Assert.Single(completed);
        Assert.False(done.Success);
        Assert.False(done.WasCancelled);
        Assert.Equal("boom", done.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteAsync_EmitsCancelledCompleted_WhenOperationCancelledExceptionThrown()
    {
        var started = new List<PerforceCommandStartedTelemetry>();
        var completed = new List<PerforceCommandTelemetry>();
        var inner = new FakeExecutor
        {
            ExceptionToThrow = new OperationCanceledException("cancelled")
        };

        var executor = CreateTelemetryExecutor(inner, started, completed);
        var request = CreateRequest(PerforceCommandTransport.NativeJson, PerforceCommandOutputMode.TaggedJson);

        await Assert.ThrowsAsync<OperationCanceledException>(() => executor.ExecuteAsync(request));

        Assert.Single(started);
        PerforceCommandTelemetry done = Assert.Single(completed);
        Assert.False(done.Success);
        Assert.True(done.WasCancelled);
        Assert.Equal("Command was cancelled by user", done.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteAsync_UsesRawTextPreview_ForRawTransport()
    {
        var started = new List<PerforceCommandStartedTelemetry>();
        var completed = new List<PerforceCommandTelemetry>();
        const string rawText = "line1\nline2\n";
        var inner = new FakeExecutor
        {
            Result = new PerforceCommandResult
            {
                Success = true,
                Output = rawText,
                Records = [JsonSerializer.Deserialize<JsonElement>("\"ignored\"")]
            }
        };

        var executor = CreateTelemetryExecutor(inner, started, completed);
        var request = CreateRequest(PerforceCommandTransport.NativeRaw, PerforceCommandOutputMode.RawText);

        await executor.ExecuteAsync(request);

        Assert.Single(started);
        PerforceCommandTelemetry done = Assert.Single(completed);
        Assert.True(done.Success);
        Assert.Equal(rawText, done.Output);
    }

    private static TelemetryPerforceCommandExecutor CreateTelemetryExecutor(
        IPerforceCommandExecutor inner,
        List<PerforceCommandStartedTelemetry> started,
        List<PerforceCommandTelemetry> completed) =>
        new(
            inner,
            new LoggerConfiguration().CreateLogger(),
            new PerforceCommandTextFormatter(),
            telemetry => started.Add(telemetry),
            telemetry => completed.Add(telemetry));

    private static PerforceCommandRequest CreateRequest(
        PerforceCommandTransport transport,
        PerforceCommandOutputMode outputMode) =>
        new()
        {
            CommandId = Guid.NewGuid(),
            Command = "files",
            Args = ["//depot/...", "-P", "secret"],
            Connection = Connection,
            Transport = transport,
            OutputMode = outputMode,
            IsCancellable = true
        };

    private sealed class FakeExecutor : IPerforceCommandExecutor
    {
        public PerforceCommandResult Result { get; init; } = new();
        public Exception? ExceptionToThrow { get; init; }

        public Task<PerforceCommandResult> ExecuteAsync(
            PerforceCommandRequest request,
            CancellationToken cancellationToken = default)
        {
            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            return Task.FromResult(Result);
        }

        public bool TryCancel(Guid commandId) => true;
    }
}
