using B4U.Perforce.Json;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using Serilog;
using SerilogTimings.Extensions;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using static System.Net.WebRequestMethods;

namespace B4U.Perforce;

public class PerforceService
{
    private const int TelemetryOutputPreviewChars = 24_000;
    private readonly ILogger _logger;
    private readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions()
    {
        Converters = { new IndexedListConverterFactory() },
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    // Expose internals for in-assembly extensions without widening public API
    internal ILogger Logger => _logger;
    internal JsonSerializerOptions SerializerOptions => JsonOptions;
    internal PerforceConnectionPool ConnectionPool => _connectionPool;

    private readonly PerforceConnectionPool _connectionPool;

    /// <summary>
    /// Tracks active CLI commands that can be cancelled.
    /// Key: CommandId, Value: (CancellationTokenSource, Process)
    /// </summary>
    private readonly ConcurrentDictionary<Guid, (CancellationTokenSource Cts, Process? Process)> _activeCliCommands = new();

    // Connection details - injected by caller
    public string? Port { get; set; }
    public string? User { get; set; }
    public string? Client { get; set; }
    public string? Password { get; set; }

    /// <summary>
    /// Callback invoked when authentication fails. Presents a login prompt and returns
    /// </summary>
    public Func<string, string, Task<bool>>? LoginRequestCallback { get; set; }

    /// <summary>
    /// Raised before a Perforce command executes.
    /// </summary>
    public event EventHandler<PerforceCommandStartedTelemetry>? CommandStarted;

    /// <summary>
    /// Raised after a Perforce command completes.
    /// </summary>
    public event EventHandler<PerforceCommandTelemetry>? CommandCompleted;

    /// <summary>
    /// Maximum number of authentication retry attempts.
    /// </summary>
    private const int MaxAuthRetries = 3;

    // TODO: Caches

    public PerforceService(ILogger logger)
    {
        _logger = logger;
        _connectionPool = new PerforceConnectionPool();
    }

    /// <summary>
    /// Attempts to cancel a running command by its ID.
    /// Supports both CLI commands (process kill) and native commands (via KeepAlive callback).
    /// </summary>
    /// <param name="commandId">The ID of the command to cancel.</param>
    /// <returns>True if cancellation was requested; false if command not found or already completed.</returns>
    public bool CancelCommand(Guid commandId)
    {
        // Try CLI cancellation first
        if (_activeCliCommands.TryRemove(commandId, out var entry))
        {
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

        // Try native cancellation
        if (_connectionPool.CancelNativeCommand(commandId))
        {
            _logger.Information("Cancelling native command {CommandId}", commandId);
            return true;
        }

        _logger.Debug("CancelCommand: Command {CommandId} not found in active commands", commandId);
        return false;
    }

    public Task<string?> RunAsync(string command, params string[] args) =>
        string.IsNullOrEmpty(Port) ? RunCliAsync(command, args) : RunNativeAsync(command, args);

    public Task<string?> RunRawAsync(string command, params string[] args) =>
        string.IsNullOrEmpty(Port) ? RunCliAsync(command, args) : RunNativeRawAsync(command, args);

    public async Task<IReadOnlyList<JsonElement>> RunWithInputAsync(
        string command,
        string[] args,
        Func<string> inputProvider)
    {
        if (string.IsNullOrEmpty(Port) || string.IsNullOrEmpty(User) || string.IsNullOrEmpty(Client))
        {
            return [];
        }

        Guid commandId = Guid.NewGuid();
        var startedAtUtc = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        string commandText = BuildSanitizedCommandText(command, args);
        EmitCommandStarted(new PerforceCommandStartedTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = startedAtUtc,
            CommandText = commandText,
            ConnectionKey = BuildConnectionKey(),
            Transport = PerforceCommandTransport.NativeWithInput
        });
        _logger.Information("Running native command with input: {CommandText}", commandText);

        try
        {
            IReadOnlyList<JsonElement> result = await _connectionPool
                .RunWithInputAsync(Port!, User!, Client!, Password, command, args, inputProvider)
                .ConfigureAwait(false);

            EmitCommandCompleted(new PerforceCommandTelemetry
            {
                CommandId = commandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = BuildConnectionKey(),
                Transport = PerforceCommandTransport.NativeWithInput,
                Success = true,
                Output = BuildJsonElementsPreview(result),
                ErrorMessage = null
            });

            return result;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunWithInputAsync threw an exception");
            EmitCommandCompleted(new PerforceCommandTelemetry
            {
                CommandId = commandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = BuildConnectionKey(),
                Transport = PerforceCommandTransport.NativeWithInput,
                Success = false,
                Output = null,
                ErrorMessage = ex.Message
            });
            throw;
        }
    }

    private async Task<string?> RunNativeRawAsync(string command, params string[] args)
    {
        if (string.IsNullOrEmpty(Port) || string.IsNullOrEmpty(User) || string.IsNullOrEmpty(Client))
            return null;

        Guid commandId = Guid.NewGuid();
        var startedAtUtc = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        string commandText = BuildSanitizedCommandText(command, args);
        EmitCommandStarted(new PerforceCommandStartedTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = startedAtUtc,
            CommandText = commandText,
            ConnectionKey = BuildConnectionKey(),
            Transport = PerforceCommandTransport.NativeRaw,
            IsCancellable = true
        });
        _logger.Information("Running native command: {CommandText}", commandText);

        try
        {
            IReadOnlyList<JsonElement> result = await _connectionPool.RunRawAsync(Port!, User!, Client!, Password, command, commandId, args).ConfigureAwait(false);
            var textBuilder = new StringBuilder();
            foreach (var elem in result)
            {
                if (elem.ValueKind == JsonValueKind.String)
                {
                    var s = elem.GetString() ?? string.Empty;
                    if (s.Length == 0) continue;
                    textBuilder.Append(s);
                    // Ensure exactly one line break between records
                    if (!(s.EndsWith('\n') || s.EndsWith("\r\n")))
                        textBuilder.Append('\n');
                }
            }
            string output = textBuilder.ToString();
            EmitCommandCompleted(new PerforceCommandTelemetry
            {
                CommandId = commandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = BuildConnectionKey(),
                Transport = PerforceCommandTransport.NativeRaw,
                Success = true,
                Output = BuildTextPreview(output),
                ErrorMessage = null
            });
            return output;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunNativeRawAsync threw an exception");
            EmitCommandCompleted(new PerforceCommandTelemetry
            {
                CommandId = commandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = BuildConnectionKey(),
                Transport = PerforceCommandTransport.NativeRaw,
                Success = false,
                Output = null,
                ErrorMessage = ex.Message
            });
            return null;
        }
    }

    private async Task<string?> RunNativeAsync(string command, params string[] args)
    {
        if (string.IsNullOrEmpty(Port) || string.IsNullOrEmpty(User) || string.IsNullOrEmpty(Client))
            return null;

        Guid commandId = Guid.NewGuid();
        var startedAtUtc = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        string commandText = BuildSanitizedCommandText(command, args);
        EmitCommandStarted(new PerforceCommandStartedTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = startedAtUtc,
            CommandText = commandText,
            ConnectionKey = BuildConnectionKey(),
            Transport = PerforceCommandTransport.NativeJson,
            IsCancellable = true
        });
        _logger.Information("Running native command: {CommandText}", commandText);

        int authAttempts = 0;
        while (authAttempts <= MaxAuthRetries)
        {
            try
            {
                IReadOnlyList<JsonElement> result = await _connectionPool.RunAsync(Port!, User!, Client!, Password, command, commandId, args).ConfigureAwait(false);
                string serialized = string.Join('\n', result.Select(elem => JsonSerializer.Serialize(elem)));

                EmitCommandCompleted(new PerforceCommandTelemetry
                {
                    CommandId = commandId,
                    StartedAtUtc = startedAtUtc,
                    DurationMs = stopwatch.ElapsedMilliseconds,
                    CommandText = commandText,
                    ConnectionKey = BuildConnectionKey(),
                    Transport = PerforceCommandTransport.NativeJson,
                    Success = true,
                    Output = BuildTextPreview(serialized),
                    ErrorMessage = null
                });
                return serialized;
            }
            catch (PerforceException pex) when (IsPasswordError(pex.Message))
            {
                // Password error - handle authentication retry
                if (LoginRequestCallback != null && authAttempts < MaxAuthRetries)
                {
                    _logger.Warning("Authentication failed for user {User}, requesting password (attempt {Attempt}/{Max})",
                        User, authAttempts + 1, MaxAuthRetries);

                    var loggedIn = await LoginRequestCallback(User!, Client!).ConfigureAwait(false);

                    if (!loggedIn)
                    {
                        _logger.Information("User cancelled password prompt");
                        EmitCommandCompleted(new PerforceCommandTelemetry
                        {
                            CommandId = commandId,
                            StartedAtUtc = startedAtUtc,
                            DurationMs = stopwatch.ElapsedMilliseconds,
                            CommandText = commandText,
                            ConnectionKey = BuildConnectionKey(),
                            Transport = PerforceCommandTransport.NativeJson,
                            Success = false,
                            Output = null,
                            ErrorMessage = "User cancelled password prompt."
                        });
                        return null;
                    }

                    authAttempts++;
                    _logger.Information("Ticket-based authentication succeeded");
                    _logger.Debug("Retrying command after authentication (attempt {Attempt})", authAttempts);
                    continue;
                }
                else
                {
                    _logger.Error("Authentication failed and no callback available or max retries ({MaxRetries}) exceeded", MaxAuthRetries);
                    EmitCommandCompleted(new PerforceCommandTelemetry
                    {
                        CommandId = commandId,
                        StartedAtUtc = startedAtUtc,
                        DurationMs = stopwatch.ElapsedMilliseconds,
                        CommandText = commandText,
                        ConnectionKey = BuildConnectionKey(),
                        Transport = PerforceCommandTransport.NativeJson,
                        Success = false,
                        Output = null,
                        ErrorMessage = $"Authentication failed (retries: {MaxAuthRetries})."
                    });
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "RunNativeAsync threw an exception");
                EmitCommandCompleted(new PerforceCommandTelemetry
                {
                    CommandId = commandId,
                    StartedAtUtc = startedAtUtc,
                    DurationMs = stopwatch.ElapsedMilliseconds,
                    CommandText = commandText,
                    ConnectionKey = BuildConnectionKey(),
                    Transport = PerforceCommandTransport.NativeJson,
                    Success = false,
                    Output = null,
                    ErrorMessage = ex.Message
                });
                return null;
            }
        }

        _logger.Error("Authentication failed after {MaxRetries} attempts", MaxAuthRetries);
        EmitCommandCompleted(new PerforceCommandTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = startedAtUtc,
            DurationMs = stopwatch.ElapsedMilliseconds,
            CommandText = commandText,
            ConnectionKey = BuildConnectionKey(),
            Transport = PerforceCommandTransport.NativeJson,
            Success = false,
            Output = null,
            ErrorMessage = $"Authentication failed after {MaxAuthRetries} attempts."
        });
        return null;
    }

    /// <summary>
    /// Checks if the response contains a Perforce password authentication error.
    /// </summary>
    /// <param name="response">The response string from Perforce</param>
    /// <returns>True if password error detected, false otherwise</returns>
    private static bool IsPasswordError(string? response)
    {
        if (string.IsNullOrEmpty(response))
            return false;

        if (ContainsAuthFailureText(response))
            return true;

        // Response may contain one or more JSON objects separated by newlines.
        // Different providers may emit either {"data":...} or {"message":...},
        // so detect by content rather than by a fixed property name.
        try
        {
            var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                if (ContainsAuthFailureText(line))
                {
                    return true;
                }
            }
        }
        catch
        {
            // If parsing fails, not a password error
            return false;
        }

        return false;
    }

    private static bool ContainsAuthFailureText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return (text.Contains("Perforce password", StringComparison.OrdinalIgnoreCase)
                && (text.Contains("invalid", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("unset", StringComparison.OrdinalIgnoreCase)))
               || text.Contains("session has expired", StringComparison.OrdinalIgnoreCase)
               || text.Contains("please login again", StringComparison.OrdinalIgnoreCase)
               || text.Contains("please log in again", StringComparison.OrdinalIgnoreCase)
               || text.Contains("password invalid", StringComparison.OrdinalIgnoreCase)
               || text.Contains("ticket expired", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<string?> RunCliAsync(string command,  params string[] args)
    {
        Guid commandId = Guid.NewGuid();
        var startedAtUtc = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        string commandText = BuildSanitizedCommandText(command, args);
        var cts = new CancellationTokenSource();

        EmitCommandStarted(new PerforceCommandStartedTelemetry
        {
            CommandId = commandId,
            StartedAtUtc = startedAtUtc,
            CommandText = commandText,
            ConnectionKey = BuildConnectionKey(),
            Transport = PerforceCommandTransport.CliJson,
            IsCancellable = true
        });
        var cmd = $"-c {Client} -p {Port} -u {User} -Mj -ztag {command} {string.Join(' ', args)}";
        _logger.Information("Running command: p4 {Args}", cmd);

        Process? process = null;
        bool wasCancelled = false;

        try
        {
            process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "p4",
                    Arguments = cmd,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            // Register for cancellation tracking
            _activeCliCommands[commandId] = (cts, process);

            process.Start();

            var outputTask = process.StandardOutput.ReadToEndAsync(cts.Token);
            var errorTask = process.StandardError.ReadToEndAsync(cts.Token);

            try
            {
                await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                wasCancelled = true;
                _logger.Information("Command {CommandId} was cancelled", commandId);
            }

            string output = string.Empty;
            string error = string.Empty;

            if (!wasCancelled)
            {
                output = await outputTask.ConfigureAwait(false);
                error = await errorTask.ConfigureAwait(false);
            }

            bool success = !wasCancelled && process.ExitCode == 0;
            if (!wasCancelled && process.ExitCode != 0)
            {
                _logger.Error("p4 exited with code {Code}: {Error}", process.ExitCode, error);
            }

            EmitCommandCompleted(new PerforceCommandTelemetry
            {
                CommandId = commandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = BuildConnectionKey(),
                Transport = PerforceCommandTransport.CliJson,
                Success = success,
                WasCancelled = wasCancelled,
                Output = wasCancelled ? null : BuildTextPreview(output),
                ErrorMessage = wasCancelled
                    ? "Command was cancelled by user"
                    : (string.IsNullOrWhiteSpace(error) ? null : BuildTextPreview(error)),
                ExitCode = wasCancelled ? null : process.ExitCode
            });

            return wasCancelled ? null : output;
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
            _logger.Information("Command {CommandId} was cancelled", commandId);
            EmitCommandCompleted(new PerforceCommandTelemetry
            {
                CommandId = commandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = BuildConnectionKey(),
                Transport = PerforceCommandTransport.CliJson,
                Success = false,
                WasCancelled = true,
                Output = null,
                ErrorMessage = "Command was cancelled by user"
            });
            return null;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunCliAsync threw an exception");
            EmitCommandCompleted(new PerforceCommandTelemetry
            {
                CommandId = commandId,
                StartedAtUtc = startedAtUtc,
                DurationMs = stopwatch.ElapsedMilliseconds,
                CommandText = commandText,
                ConnectionKey = BuildConnectionKey(),
                Transport = PerforceCommandTransport.CliJson,
                Success = false,
                WasCancelled = wasCancelled,
                Output = null,
                ErrorMessage = ex.Message
            });
            return null;
        }
        finally
        {
            _activeCliCommands.TryRemove(commandId, out _);
            process?.Dispose();
            cts.Dispose();
        }
    }

    private void EmitCommandStarted(PerforceCommandStartedTelemetry telemetry)
    {
        try
        {
            CommandStarted?.Invoke(this, telemetry);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Perforce command-start telemetry subscriber threw an exception");
        }
    }

    private void EmitCommandCompleted(PerforceCommandTelemetry telemetry)
    {
        try
        {
            CommandCompleted?.Invoke(this, telemetry);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Perforce command telemetry subscriber threw an exception");
        }
    }

    private string BuildConnectionKey() =>
        $"{Port ?? "<no-port>"}|{User ?? "<no-user>"}|{Client ?? "<no-client>"}";

    private static string BuildSanitizedCommandText(string command, IReadOnlyList<string> args)
    {
        if (args == null || args.Count == 0)
        {
            return $"p4 {command}";
        }

        var sanitized = new string[args.Count];
        bool redactNext = false;
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i] ?? string.Empty;
            if (redactNext)
            {
                sanitized[i] = "***";
                redactNext = false;
                continue;
            }

            if (arg.Equals("-P", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("--password", StringComparison.OrdinalIgnoreCase))
            {
                sanitized[i] = arg;
                redactNext = true;
                continue;
            }

            if (arg.StartsWith("-P", StringComparison.OrdinalIgnoreCase) && arg.Length > 2)
            {
                sanitized[i] = "-P***";
                continue;
            }

            sanitized[i] = arg;
        }

        return $"p4 {command} {string.Join(" ", sanitized)}";
    }

    private static string? BuildTextPreview(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        if (text.Length <= TelemetryOutputPreviewChars)
        {
            return text;
        }

        return $"{text[..TelemetryOutputPreviewChars]}\n... [truncated]";
    }

    private static string BuildJsonElementsPreview(IReadOnlyList<JsonElement> elements)
    {
        if (elements.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (int i = 0; i < elements.Count; i++)
        {
            string serialized = JsonSerializer.Serialize(elements[i]);
            if (builder.Length + serialized.Length > TelemetryOutputPreviewChars)
            {
                builder.AppendLine("... [truncated]");
                break;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
            }

            builder.Append(serialized);
        }

        return builder.ToString();
    }

    public static List<FileDiff> ParseDiff2Files(string output, int numContext)
    {
        var fileDiffs = new List<FileDiff>();
        FileDiff? currentFileDiff = null;
        DiffChunk? currentChunk = null;

        var chunkBuilder = new StringBuilder();   // holds lines for the *current* chunk
        var fileBuilder = new StringBuilder();   // holds all lines for the *current* file

        using var reader = new StringReader(output); // newline-agnostic
        string? rawLine;
        while ((rawLine = reader.ReadLine()) != null)
        {
            var line = rawLine; // do not trim; preserve significant spaces and empties

            // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€ 1. New file-diff header â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
            if (line.StartsWith("===="))
            {
                // finish any open chunk for the previous file
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff!.Chunks.Add(currentChunk);
                    currentChunk = null;
                    chunkBuilder.Clear();
                }

                // finish the previous file-diff
                if (currentFileDiff != null)
                {
                    currentFileDiff.Text = fileBuilder.ToString();
                    fileDiffs.Add(currentFileDiff);
                    fileBuilder.Clear();
                }

                // skip identical blocks entirely
                if (line.Contains("identical"))
                {
                    currentFileDiff = null;
                    continue;
                }

                // build a new FileDiff from the header line
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var leftFile = parts.Length > 1 ? parts[1] : string.Empty;
                var rightFile = parts.Length > 4 ? parts[4] : string.Empty;

                currentFileDiff = new FileDiff
                {
                    Extension = GetDepotExtension(leftFile),
                    LeftFile = leftFile,
                    RightFile = rightFile,
                    Chunks = [],
                    NumContextLines = numContext,
                    IsDiff2 = true
                };

                continue;
            }

            // if weâ€™re not inside a non-identical block, skip
            if (currentFileDiff == null)
                continue;

            // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€ 2. Chunk header (@@ â€¦ @@) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
            if (line.StartsWith("@@"))
            {
                // close previous chunk
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff.Chunks.Add(currentChunk);
                    chunkBuilder.Clear();
                }

                // start new chunk
                currentChunk = new DiffChunk
                {
                    RangeInfo = DiffRangeInfo.Parse(line),
                    Text = string.Empty
                };

                fileBuilder.AppendLine(line);       // keep chunk header in file-text
                continue;
            }

            // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€ 3. Regular diff line â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
            chunkBuilder.AppendLine(line);
            fileBuilder.AppendLine(line);
        }

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€ 4. Flush any leftovers at EOF â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (currentChunk != null && currentFileDiff != null)
        {
            currentChunk.Text = chunkBuilder.ToString();
            currentFileDiff.Chunks.Add(currentChunk);
        }

        if (currentFileDiff != null)
        {
            currentFileDiff.Text = fileBuilder.ToString();
            fileDiffs.Add(currentFileDiff);
        }

        return fileDiffs;
    }

    public static List<FileDiff> ParseDiffFiles(string output, int numContext)
    {
        var fileDiffs = new List<FileDiff>();
        FileDiff? currentFileDiff = null;
        DiffChunk? currentChunk = null;

        var chunkBuilder = new StringBuilder(); // holds lines for the current chunk
        var fileBuilder  = new StringBuilder(); // holds all lines for the current file

        // Extract the filename from a GNU diff header line
        // examples:
        //  --- //depot/path/file  2025-08-11 16:24:41.000000000 -0400
        //  +++ C:\work\file.txt   2025-08-11 16:24:41.000000000 -0400
        // split on first TAB if present, otherwise on first run of 2+ spaces
        static string ParseHeaderPath(string headerLine, string prefix)
        {
            // Extract everything after the prefix
            if (!headerLine.StartsWith(prefix))
                return headerLine.TrimEnd();

            var rest = headerLine[prefix.Length..];

            // Handle tabs if present
            int tabIdx = rest.IndexOf('\t');
            if (tabIdx >= 0)
                return rest[..tabIdx].TrimEnd();

            // Find the timestamp separator (typically two or more spaces)
            // But first check if we have any content at all
            if (string.IsNullOrEmpty(rest))
                return string.Empty;

            // Look for two consecutive spaces which typically separate path from timestamp
            for (int i = 0; i < rest.Length - 1; i++)
            {
                if (rest[i] == ' ' && rest[i + 1] == ' ')
                {
                    return rest[..i].TrimEnd();
                }
            }
            return rest.TrimEnd();
        }

        string? pendingLeftHeader = null;  // we see --- first, hold it until +++
        using var reader2 = new StringReader(output); // newline-agnostic
        string? rawLine2;
        while ((rawLine2 = reader2.ReadLine()) != null)
        {
            var line = rawLine2; // do not trim; preserve significant spaces and empties

            // 1) Detect file headers: --- then +++
            if (line.StartsWith("--- "))
            {
                // finalize previous chunk
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff!.Chunks.Add(currentChunk);
                    currentChunk = null;
                    chunkBuilder.Clear();
                }

                // finalize previous file
                if (currentFileDiff != null)
                {
                    currentFileDiff.Text = fileBuilder.ToString();
                    fileDiffs.Add(currentFileDiff);
                    currentFileDiff = null;
                    fileBuilder.Clear();
                }

                pendingLeftHeader = line; // wait for +++
                continue;
            }

            if (line.StartsWith("+++ ") && pendingLeftHeader != null)
            {
                // start new file diff
                var leftPath  = ParseHeaderPath(pendingLeftHeader, "--- ");
                var rightPath = ParseHeaderPath(line, "+++ ");

                currentFileDiff = new FileDiff
                {
                    Extension = GetDepotExtension(leftPath),
                    LeftFile = leftPath,
                    RightFile = rightPath,
                    Chunks = [],
                    NumContextLines = numContext,
                    IsDiff2 = false
                };

                // keep headers in file text
                fileBuilder.AppendLine(pendingLeftHeader);
                fileBuilder.AppendLine(line);

                pendingLeftHeader = null;
                continue;
            }

            // if we are not inside a file block yet, ignore lines until headers appear
            if (currentFileDiff == null)
                continue;

            // 2) Chunk header
            if (line.StartsWith("@@"))
            {
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff.Chunks.Add(currentChunk);
                    chunkBuilder.Clear();
                }

                currentChunk = new DiffChunk
                {
                    RangeInfo = DiffRangeInfo.Parse(line),
                    Text = string.Empty
                };

                fileBuilder.AppendLine(line); // keep hunk header
                continue;
            }

            // 3) Handle possible binary lines or no-newline markers gracefully
            // p4 diff may output lines like "Binary files X and Y differ" if you omit -dl
            // We just include them in the file text and current chunk if any
            if (currentChunk == null)
            {
                // We have file headers but no chunk yet, still capture any lines
                // that appear before the first @@ (rare, but safe)
                fileBuilder.AppendLine(line);
            }
            else
            {
                chunkBuilder.AppendLine(line);
                fileBuilder.AppendLine(line);
            }
        }

        // 4) Flush EOF
        if (currentChunk != null && currentFileDiff != null)
        {
            currentChunk.Text = chunkBuilder.ToString();
            currentFileDiff.Chunks.Add(currentChunk);
        }

        if (currentFileDiff != null)
        {
            currentFileDiff.Text = fileBuilder.ToString();
            fileDiffs.Add(currentFileDiff);
        }

        return fileDiffs;
    }

    public static string GetDepotExtension(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
            return string.Empty;

        // Trim off CL format @12345 or revision format #2
        int revPos = depotPath.IndexOfAny(['@', '#']);
        if (revPos >= 0)
            depotPath = depotPath[..revPos];

        return Path.GetExtension(depotPath);
    }
}
