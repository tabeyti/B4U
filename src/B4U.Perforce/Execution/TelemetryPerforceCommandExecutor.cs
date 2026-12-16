using System.Diagnostics;
using B4U.Perforce.Models;
using Serilog;

namespace B4U.Perforce.Execution;

internal sealed class TelemetryPerforceCommandExecutor : IPerforceCommandExecutor
{
    private readonly IPerforceCommandExecutor _inner;
    private readonly ILogger _logger;
    private readonly PerforceCommandTextFormatter _formatter;
    private readonly Action<PerforceCommandStartedTelemetry> _emitStarted;
    private readonly Action<PerforceCommandTelemetry> _emitCompleted;

    public TelemetryPerforceCommandExecutor(
        IPerforceCommandExecutor inner,
        ILogger logger,
        PerforceCommandTextFormatter formatter,
        Action<PerforceCommandStartedTelemetry> emitStarted,
        Action<PerforceCommandTelemetry> emitCompleted)
    {
        _inner = inner;
        _logger = logger;
        _formatter = formatter;
        _emitStarted = emitStarted;
        _emitCompleted = emitCompleted;
    }

    public bool TryCancel(Guid commandId) => _inner.TryCancel(commandId);

    public void ResetConnection(PerforceConnectionSettings connection) => _inner.ResetConnection(connection);

    public async Task<PerforceCommandResult> ExecuteAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        string commandText = _formatter.BuildSanitizedCommandText(request.Command, request.Args);
        string connectionKey = _formatter.BuildConnectionKey(request.Connection);
        DateTime startedAtUtc = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();

        _emitStarted(new PerforceCommandStartedTelemetry
        {
            CommandId = request.CommandId,
            StartedAtUtc = startedAtUtc,
            CommandText = commandText,
            ConnectionKey = connectionKey,
            CommandGroupId = request.CommandGroupId,
            CommandGroupName = request.CommandGroupName,
            Transport = request.Transport,
            IsCancellable = request.IsCancellable
        });

        try
        {
            PerforceCommandResult result = await _inner.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            _emitCompleted(new PerforceCommandTelemetry
            {
                CommandId = request.CommandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = connectionKey,
                CommandGroupId = request.CommandGroupId,
                CommandGroupName = request.CommandGroupName,
                Transport = request.Transport,
                Success = result.Success,
                WasCancelled = result.WasCancelled,
                WarningMessages = result.WarningMessages,
                Output = BuildOutputPreview(request, result),
                ErrorMessage = BuildErrorPreview(result),
                ExitCode = result.ExitCode
            });

            return result;
        }
        catch (OperationCanceledException)
        {
            _emitCompleted(new PerforceCommandTelemetry
            {
                CommandId = request.CommandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = connectionKey,
                CommandGroupId = request.CommandGroupId,
                CommandGroupName = request.CommandGroupName,
                Transport = request.Transport,
                Success = false,
                WasCancelled = true,
                ErrorMessage = "Command was cancelled by user"
            });
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Perforce command execution threw an exception");
            _emitCompleted(new PerforceCommandTelemetry
            {
                CommandId = request.CommandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = connectionKey,
                CommandGroupId = request.CommandGroupId,
                CommandGroupName = request.CommandGroupName,
                Transport = request.Transport,
                Success = false,
                WasCancelled = false,
                ErrorMessage = ex.Message
            });
            throw;
        }
    }

    private string? BuildOutputPreview(PerforceCommandRequest request, PerforceCommandResult result)
    {
        if (!request.CaptureOutputPreview)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(result.Output))
        {
            return _formatter.BuildTextPreview(result.Output);
        }

        if (result.Records.Count == 0)
        {
            return null;
        }

        if (request.UseJsonElementsPreview)
        {
            return _formatter.BuildJsonElementsPreview(result.Records);
        }

        return _formatter.BuildTextPreview(_formatter.SerializeJsonLines(result.Records));
    }

    private string? BuildErrorPreview(PerforceCommandResult result) =>
        string.IsNullOrWhiteSpace(result.ErrorOutput)
            ? null
            : _formatter.BuildTextPreview(result.ErrorOutput);
}
