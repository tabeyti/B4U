using System.Collections.Concurrent;
using System.Diagnostics;
using B4U.Perforce.Models;
using Serilog;

namespace B4U.Perforce.Execution;

internal sealed class CliPerforceCommandExecutor : IPerforceCommandExecutor
{
    private readonly ILogger _logger;
    private readonly PerforceCommandTextFormatter _formatter;
    private readonly ConcurrentDictionary<Guid, (CancellationTokenSource Cts, Process? Process)> _activeCommands = new();

    public CliPerforceCommandExecutor(ILogger logger, PerforceCommandTextFormatter formatter)
    {
        _logger = logger;
        _formatter = formatter;
    }

    public bool TryCancel(Guid commandId)
    {
        if (!_activeCommands.TryRemove(commandId, out var entry))
        {
            return false;
        }

        _logger.Information("Cancelling CLI command {CommandId}", commandId);

        try
        {
            entry.Cts.Cancel();
            if (entry.Process is { HasExited: false } process)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    _logger.Debug("Killed process for command {CommandId}", commandId);
                }
                catch (Exception ex)
                {
                    _logger.Warning(ex, "Failed to kill process for command {CommandId}", commandId);
                }
            }

            return true;
        }
        finally
        {
            entry.Cts.Dispose();
        }
    }

    public async Task<PerforceCommandResult> ExecuteAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Transport is not (PerforceCommandTransport.CliJson or PerforceCommandTransport.CliText))
        {
            throw new InvalidOperationException($"CLI executor cannot handle transport {request.Transport}.");
        }

        bool jsonOutput = request.OutputMode == PerforceCommandOutputMode.TaggedJson;
        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Process? process = null;

        _logger.Information("Running command: p4 {Args}", _formatter.BuildCliCommandPreview(request));
        try
        {
            process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "p4",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = request.InputProvider is not null,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.StartInfo.ArgumentList.Add("-c");
            process.StartInfo.ArgumentList.Add(request.Connection.Client);
            process.StartInfo.ArgumentList.Add("-p");
            process.StartInfo.ArgumentList.Add(request.Connection.Port);
            process.StartInfo.ArgumentList.Add("-u");
            process.StartInfo.ArgumentList.Add(request.Connection.User);
            if (!string.IsNullOrWhiteSpace(request.Connection.Password))
            {
                process.StartInfo.ArgumentList.Add("-P");
                process.StartInfo.ArgumentList.Add(request.Connection.Password);
            }

            if (jsonOutput)
            {
                process.StartInfo.ArgumentList.Add("-Mj");
                process.StartInfo.ArgumentList.Add("-ztag");
            }

            process.StartInfo.ArgumentList.Add(request.Command);
            foreach (string arg in request.Args)
            {
                process.StartInfo.ArgumentList.Add(arg);
            }

            _activeCommands[request.CommandId] = (linkedCts, process);

            process.Start();
            if (request.InputProvider is not null)
            {
                await process.StandardInput.WriteAsync(request.InputProvider()).ConfigureAwait(false);
                await process.StandardInput.FlushAsync(linkedCts.Token).ConfigureAwait(false);
                process.StandardInput.Close();
            }

            string output = await process.StandardOutput.ReadToEndAsync(linkedCts.Token).ConfigureAwait(false);
            string error = await process.StandardError.ReadToEndAsync(linkedCts.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);

            bool success = process.ExitCode == 0;
            if (!success)
            {
                _logger.Error("p4 exited with code {Code}: {Error}", process.ExitCode, error);
            }

            return new PerforceCommandResult
            {
                Success = success,
                ExitCode = process.ExitCode,
                Output = output,
                ErrorOutput = string.IsNullOrWhiteSpace(error) ? null : error
            };
        }
        catch (OperationCanceledException)
        {
            _logger.Information("Command {CommandId} was cancelled", request.CommandId);
            return new PerforceCommandResult
            {
                Success = false,
                WasCancelled = true,
                ErrorOutput = "Command was cancelled by user"
            };
        }
        finally
        {
            _activeCommands.TryRemove(request.CommandId, out _);
            process?.Dispose();
            linkedCts.Dispose();
        }
    }
}
