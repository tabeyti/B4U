using B4U.Perforce.Execution;
using B4U.Perforce.Json;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using Serilog;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace B4U.Perforce;

public class PerforceService
{
    private readonly ILogger _logger;
    private readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new IndexedListConverterFactory() },
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    // Expose internals for in-assembly extensions without widening public API
    internal ILogger Logger => _logger;
    internal JsonSerializerOptions SerializerOptions => JsonOptions;
    internal PerforceConnectionPool ConnectionPool => _connectionPool;
    public PerforceNativeLoggingOptions NativeLoggingOptions { get; } = new();

    private readonly PerforceConnectionPool _connectionPool;
    private readonly PerforceCommandTextFormatter _commandTextFormatter;
    private readonly IPerforceCommandExecutor _nativeExecutor;
    private readonly IPerforceCommandExecutor _nativeAuthExecutor;
    private readonly IPerforceCommandExecutor _cliExecutor;
    private readonly AsyncLocal<PerforceCommandGroupScope?> _currentCommandGroup = new();

    // Connection details - injected by caller
    public string? Port { get; set; }
    public string? User { get; set; }
    public string? Client { get; set; }
    public string? Password { get; set; }

    /// <summary>
    /// Callback invoked when authentication fails. Presents a login prompt and returns
    /// </summary>
    public Func<string, string, string, Task<bool>>? LoginRequestCallback { get; set; }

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

    public PerforceService(ILogger logger)
    {
        _logger = logger;
        _connectionPool = new PerforceConnectionPool(_logger, NativeLoggingOptions);
        _commandTextFormatter = new PerforceCommandTextFormatter();
        var diagnosticSession = new DiagnosticPerforceCommandSession(_logger, _commandTextFormatter);

        var nativeBaseExecutor = new NativePerforceCommandExecutor(_connectionPool);
        var nativeAuthExecutor = new AuthenticationRetryPerforceCommandExecutor(nativeBaseExecutor, _logger);

        _nativeExecutor = new TelemetryPerforceCommandExecutor(
            new DiagnosticPerforceCommandExecutor(nativeBaseExecutor, diagnosticSession),
            _logger,
            _commandTextFormatter,
            EmitCommandStarted,
            EmitCommandCompleted);

        _nativeAuthExecutor = new TelemetryPerforceCommandExecutor(
            new DiagnosticPerforceCommandExecutor(nativeAuthExecutor, diagnosticSession),
            _logger,
            _commandTextFormatter,
            EmitCommandStarted,
            EmitCommandCompleted);

        _cliExecutor = new TelemetryPerforceCommandExecutor(
            new DiagnosticPerforceCommandExecutor(
                new CliPerforceCommandExecutor(_logger, _commandTextFormatter),
                diagnosticSession),
            _logger,
            _commandTextFormatter,
            EmitCommandStarted,
            EmitCommandCompleted);
    }

    /// <summary>
    /// Updates runtime native logging behavior for the Perforce bridge.
    /// </summary>
    public void ConfigureNativeLogging(bool enabled, bool includeRawPayloads)
    {
        NativeLoggingOptions.Enabled = enabled;
        NativeLoggingOptions.IncludeRawPayloads = includeRawPayloads;
        Environment.SetEnvironmentVariable("B4U_NATIVE_LOG_ENABLED", enabled ? "1" : "0");
        Environment.SetEnvironmentVariable("B4U_NATIVE_LOG_INCLUDE_PAYLOADS", includeRawPayloads ? "1" : "0");

        string? nativeLogFile = Environment.GetEnvironmentVariable("B4U_NATIVE_LOG_FILE");
        try
        {
            PerforceConnection.Native.p4_configure_logging(
                enabled ? 1 : 0,
                includeRawPayloads ? 1 : 0,
                nativeLogFile);
        }
        catch (DllNotFoundException ex)
        {
            _logger.Warning(ex, "Native Perforce logging could not be configured because the native library was not found");
        }
        catch (EntryPointNotFoundException ex)
        {
            _logger.Warning(ex, "Native Perforce logging could not be configured because the native library does not expose p4_configure_logging");
        }
        catch (BadImageFormatException ex)
        {
            _logger.Warning(ex, "Native Perforce logging could not be configured because the native library could not be loaded");
        }

        _logger.Information(
            "Native Perforce logging configured. Enabled={Enabled}, IncludeRawPayloads={IncludeRawPayloads}, NativeLogFile={NativeLogFile}",
            enabled,
            includeRawPayloads,
            nativeLogFile);
    }

    /// <summary>
    /// Attempts to cancel a running command by its ID.
    /// Supports both CLI commands (process kill) and native commands (via KeepAlive callback).
    /// </summary>
    /// <param name="commandId">The ID of the command to cancel.</param>
    /// <returns>True if cancellation was requested; false if command not found or already completed.</returns>
    public bool CancelCommand(Guid commandId)
    {
        if (_cliExecutor.TryCancel(commandId))
        {
            return true;
        }

        if (_connectionPool.CancelNativeCommand(commandId))
        {
            _logger.Information("Cancelling native command {CommandId}", commandId);
            return true;
        }

        _logger.Debug("CancelCommand: Command {CommandId} not found in active commands", commandId);
        return false;
    }

    /// <summary>
    /// Begins a logical command group for all Perforce commands run in the current async flow.
    /// </summary>
    /// <param name="groupName">Readable user action name, such as <c>Refresh Workspace</c>.</param>
    /// <param name="groupId">Optional stable group identifier. A unique identifier is generated when omitted.</param>
    /// <returns>A disposable scope that restores the previous command group when disposed.</returns>
    public IDisposable BeginCommandGroup(string groupName, string? groupId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupName);

        PerforceCommandGroupScope? previous = _currentCommandGroup.Value;
        var scope = new PerforceCommandGroupScope(
            this,
            previous,
            string.IsNullOrWhiteSpace(groupId) ? BuildCommandGroupId(groupName) : groupId,
            groupName.Trim());
        _currentCommandGroup.Value = scope;
        return scope;
    }

    /// <summary>
    /// Runs a Perforce command using the active transport.
    /// Uses native execution when connection settings are present; otherwise falls back to CLI.
    /// </summary>
    /// <param name="command">Perforce command verb (for example, <c>files</c> or <c>changes</c>).</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <returns>
    /// Tagged JSON lines as text when execution succeeds; otherwise <see langword="null"/>.
    /// </returns>
    public virtual Task<string?> RunAsync(string command, params string[] args) =>
        string.IsNullOrEmpty(Port) ? RunCliAsync(command, args) : RunNativeAsync(command, args);

    /// <summary>
    /// Runs a Perforce command using the active transport and returns tagged JSON records directly.
    /// Native execution avoids the legacy JSON-lines string serialization round trip.
    /// </summary>
    /// <param name="command">Perforce command verb.</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <returns>The structured tagged records returned by Perforce.</returns>
    public virtual Task<IReadOnlyList<JsonElement>> RunRecordsAsync(string command, params string[] args) =>
        string.IsNullOrEmpty(Port) ? RunCliRecordsAsync(command, args) : RunNativeRecordsAsync(command, args);

    /// <summary>
    /// Runs a Perforce command using the active transport and returns tagged JSON records directly.
    /// Native execution avoids the legacy JSON-lines string serialization round trip.
    /// </summary>
    /// <param name="command">Perforce command verb.</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <param name="cancellationToken">Token used to request command cancellation.</param>
    /// <returns>The structured tagged records returned by Perforce.</returns>
    public virtual Task<IReadOnlyList<JsonElement>> RunRecordsAsync(
        string command,
        IReadOnlyList<string> args,
        CancellationToken cancellationToken)
    {
        string[] commandArgs = args is string[] array ? array : args.ToArray();
        return string.IsNullOrEmpty(Port)
            ? RunCliRecordsAsync(command, commandArgs, cancellationToken)
            : RunNativeRecordsAsync(command, commandArgs, cancellationToken);
    }

    /// <summary>
    /// Runs a Perforce command expecting raw text output rather than tagged JSON output.
    /// </summary>
    /// <param name="command">Perforce command verb.</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <returns>Raw command output text when successful; otherwise <see langword="null"/>.</returns>
    public virtual Task<string?> RunRawAsync(string command, params string[] args) =>
        string.IsNullOrEmpty(Port) ? RunCliTextAsync(command, args) : RunNativeRawAsync(command, args);

    /// <summary>
    /// Runs a Perforce command expecting raw text output with cancellation support.
    /// </summary>
    public virtual Task<string?> RunRawAsync(
        string command,
        IReadOnlyList<string> args,
        CancellationToken cancellationToken)
    {
        string[] commandArgs = args is string[] array ? array : args.ToArray();
        return string.IsNullOrEmpty(Port)
            ? RunCliAsync(command, jsonOutput: false, commandArgs, cancellationToken: cancellationToken)
            : RunNativeRawAsync(command, commandArgs, cancellationToken);
    }

    /// <summary>
    /// Runs a command explicitly through the CLI transport with text output mode.
    /// </summary>
    /// <param name="command">Perforce command verb.</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <returns>CLI output text when successful; otherwise <see langword="null"/>.</returns>
    public virtual Task<string?> RunCliTextAsync(string command, params string[] args) =>
        RunCliAsync(command, jsonOutput: false, args);

    /// <summary>
    /// Runs a command explicitly through the CLI transport with text input.
    /// </summary>
    /// <param name="command">Perforce command verb.</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <param name="inputProvider">Callback that supplies standard input.</param>
    /// <returns>CLI text output when successful; otherwise <see langword="null"/>.</returns>
    public virtual Task<string?> RunCliTextWithInputAsync(
        string command,
        string[] args,
        Func<string> inputProvider) =>
        RunCliAsync(command, jsonOutput: false, args, inputProvider);

    /// <summary>
    /// Runs a native command that requires interactive input from the caller.
    /// This is primarily used by login/spec flows where p4 prompts for data during execution.
    /// </summary>
    /// <param name="command">Perforce command verb.</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <param name="inputProvider">Callback that supplies input when the native layer requests it.</param>
    /// <returns>The parsed tagged JSON records produced by the command.</returns>
    public async Task<IReadOnlyList<JsonElement>> RunWithInputAsync(
        string command,
        string[] args,
        Func<string> inputProvider)
    {
        PerforceCommandResult result = await RunWithInputDetailedAsync(command, args, inputProvider).ConfigureAwait(false);
        return result.Records;
    }

    /// <summary>Runs a native command with input and returns its status, errors, and records.</summary>
    // Virtual so tests can verify form submission without a live connection.
    public virtual async Task<PerforceCommandResult> RunWithInputDetailedAsync(
        string command,
        string[] args,
        Func<string> inputProvider,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection))
        {
            return new PerforceCommandResult { Success = false, ErrorOutput = "Perforce connection not configured." };
        }

        var request = new PerforceCommandRequest
        {
            Command = command,
            Args = args,
            Connection = connection!,
            CommandId = Guid.NewGuid(),
            Transport = PerforceCommandTransport.NativeWithInput,
            OutputMode = PerforceCommandOutputMode.TaggedJson,
            InputProvider = inputProvider,
            UseJsonElementsPreview = true,
            IsCancellable = false
        };
        ApplyCurrentCommandGroup(request);

        return await _nativeExecutor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<string?> RunNativeWithProgressAsync(
        string command,
        string[] args,
        IProgress<PerforceProgressUpdate>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection))
        {
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Guid commandId = Guid.NewGuid();
        using CancellationTokenRegistration cancellationRegistration = cancellationToken.CanBeCanceled
            ? cancellationToken.Register(() => CancelCommand(commandId))
            : default;

        var request = new PerforceCommandRequest
        {
            Command = command,
            Args = args,
            Connection = connection!,
            CommandId = commandId,
            Transport = PerforceCommandTransport.NativeJson,
            OutputMode = PerforceCommandOutputMode.TaggedJson,
            ProgressMode = PerforceCommandProgressMode.Progress,
            Progress = progress,
            IsCancellable = true,
            MaxAuthRetries = MaxAuthRetries,
            AuthenticateAsync = BuildAuthenticateAsync(connection!)
        };
        ApplyCurrentCommandGroup(request);

        PerforceCommandResult result = await _nativeAuthExecutor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return null;
        }

        return _commandTextFormatter.SerializeJsonLines(result.Records);
    }

    /// <summary>
    /// Runs a native command with a direct Action callback for progress.
    /// Unlike <see cref="RunNativeWithProgressAsync"/>, this does NOT marshal progress
    /// callbacks to the UI thread via SynchronizationContext. The callback is invoked
    /// directly on the worker thread, making it suitable for high-frequency progress
    /// updates that should not flood the UI message queue.
    /// </summary>
    internal async Task<string?> RunNativeWithProgressCallbackAsync(
        string command,
        string[] args,
        Action<Native.PerforceProgressUpdate>? progressCallback,
        Action<JsonElement>? outputCallback = null,
        bool collectOutput = true,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection))
        {
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Guid commandId = Guid.NewGuid();
        using CancellationTokenRegistration cancellationRegistration = cancellationToken.CanBeCanceled
            ? cancellationToken.Register(() => CancelCommand(commandId))
            : default;

        var request = new PerforceCommandRequest
        {
            Command = command,
            Args = args,
            Connection = connection!,
            CommandId = commandId,
            Transport = PerforceCommandTransport.NativeJson,
            OutputMode = PerforceCommandOutputMode.TaggedJson,
            ProgressMode = PerforceCommandProgressMode.DirectCallback,
            DirectProgressCallback = progressCallback,
            DirectOutputCallback = outputCallback,
            CollectOutput = collectOutput,
            IsCancellable = true,
            MaxAuthRetries = MaxAuthRetries,
            AuthenticateAsync = BuildAuthenticateAsync(connection!)
        };
        ApplyCurrentCommandGroup(request);

        PerforceCommandResult result = await _nativeAuthExecutor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return null;
        }

        return _commandTextFormatter.SerializeJsonLines(result.Records);
    }

    private Task<string?> RunNativeRawAsync(string command, params string[] args) =>
        RunNativeRawAsync(command, args, CancellationToken.None);

    private async Task<string?> RunNativeRawAsync(
        string command,
        string[] args,
        CancellationToken cancellationToken)
    {
        if (!TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection))
        {
            return null;
        }

        var request = new PerforceCommandRequest
        {
            Command = command,
            Args = args,
            Connection = connection!,
            CommandId = Guid.NewGuid(),
            Transport = PerforceCommandTransport.NativeRaw,
            OutputMode = PerforceCommandOutputMode.RawText,
            IsCancellable = true,
            MaxAuthRetries = MaxAuthRetries,
            AuthenticateAsync = BuildAuthenticateAsync(connection!)
        };
        ApplyCurrentCommandGroup(request);

        try
        {
            PerforceCommandResult result = await _nativeAuthExecutor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            if (!result.Success)
            {
                return null;
            }

            return _commandTextFormatter.ConvertRawTextRecordsToText(result.Records);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunNativeRawAsync threw an exception");
            return null;
        }
    }

    private async Task<string?> RunNativeAsync(string command, params string[] args)
    {
        if (!TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection))
        {
            return null;
        }

        var request = new PerforceCommandRequest
        {
            Command = command,
            Args = args,
            Connection = connection!,
            CommandId = Guid.NewGuid(),
            Transport = PerforceCommandTransport.NativeJson,
            OutputMode = PerforceCommandOutputMode.TaggedJson,
            IsCancellable = true,
            MaxAuthRetries = MaxAuthRetries,
            AuthenticateAsync = BuildAuthenticateAsync(connection!)
        };
        ApplyCurrentCommandGroup(request);

        try
        {
            PerforceCommandResult result = await _nativeAuthExecutor.ExecuteAsync(request).ConfigureAwait(false);
            if (!result.Success)
            {
                return null;
            }

            return _commandTextFormatter.SerializeJsonLines(result.Records);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunNativeAsync threw an exception");
            return null;
        }
    }

    private Task<IReadOnlyList<JsonElement>> RunNativeRecordsAsync(string command, params string[] args) =>
        RunNativeRecordsAsync(command, args, CancellationToken.None);

    private async Task<IReadOnlyList<JsonElement>> RunNativeRecordsAsync(
        string command,
        string[] args,
        CancellationToken cancellationToken)
    {
        if (!TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection))
        {
            return [];
        }

        cancellationToken.ThrowIfCancellationRequested();
        Guid commandId = Guid.NewGuid();
        using CancellationTokenRegistration cancellationRegistration = cancellationToken.CanBeCanceled
            ? cancellationToken.Register(() => CancelCommand(commandId))
            : default;

        var request = new PerforceCommandRequest
        {
            Command = command,
            Args = args,
            Connection = connection!,
            CommandId = commandId,
            Transport = PerforceCommandTransport.NativeJson,
            OutputMode = PerforceCommandOutputMode.TaggedJson,
            IsCancellable = true,
            MaxAuthRetries = MaxAuthRetries,
            AuthenticateAsync = BuildAuthenticateAsync(connection!),
            CaptureOutputPreview = false
        };
        ApplyCurrentCommandGroup(request);

        try
        {
            PerforceCommandResult result = await _nativeAuthExecutor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            return result.Success ? result.Records : [];
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunNativeRecordsAsync threw an exception");
            return [];
        }
    }

    /// <summary>
    /// Runs a command explicitly through the CLI transport in tagged JSON mode.
    /// </summary>
    /// <param name="command">Perforce command verb.</param>
    /// <param name="args">Arguments passed to the command verb.</param>
    /// <returns>Tagged JSON lines as text when successful; otherwise <see langword="null"/>.</returns>
    public virtual Task<string?> RunCliAsync(string command, params string[] args) =>
        RunCliAsync(command, jsonOutput: true, args);

    private Task<IReadOnlyList<JsonElement>> RunCliRecordsAsync(string command, params string[] args) =>
        RunCliRecordsAsync(command, args, CancellationToken.None);

    private async Task<IReadOnlyList<JsonElement>> RunCliRecordsAsync(
        string command,
        string[] args,
        CancellationToken cancellationToken)
    {
        string? output = await RunCliAsync(command, jsonOutput: true, args, cancellationToken: cancellationToken).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseJsonElements(
            output,
            _logger,
            nameof(RunCliRecordsAsync));
    }

    private async Task<string?> RunCliAsync(
        string command,
        bool jsonOutput,
        string[] args,
        Func<string>? inputProvider = null,
        CancellationToken cancellationToken = default)
    {
        var request = new PerforceCommandRequest
        {
            Command = command,
            Args = args,
            Connection = new PerforceConnectionSettings
            {
                Port = Port ?? string.Empty,
                User = User ?? string.Empty,
                Client = Client ?? string.Empty,
                Password = Password
            },
            CommandId = Guid.NewGuid(),
            Transport = jsonOutput ? PerforceCommandTransport.CliJson : PerforceCommandTransport.CliText,
            OutputMode = jsonOutput ? PerforceCommandOutputMode.TaggedJson : PerforceCommandOutputMode.RawText,
            InputProvider = inputProvider,
            IsCancellable = true
        };
        ApplyCurrentCommandGroup(request);

        try
        {
            PerforceCommandResult result = await _cliExecutor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            return result.WasCancelled ? null : result.Output;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RunCliAsync threw an exception");
            return null;
        }
    }

    private bool TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection)
    {
        connection = null;
        if (string.IsNullOrEmpty(Port) || string.IsNullOrEmpty(User) || string.IsNullOrEmpty(Client))
        {
            return false;
        }

        connection = new PerforceConnectionSettings
        {
            Port = Port,
            User = User,
            Client = Client,
            Password = Password
        };
        return true;
    }

    /// <summary>
    /// Drops cached native clients for the active connection so the next command re-reads ticket state.
    /// </summary>
    public void ResetActiveNativeConnection()
    {
        if (!TryBuildNativeConnectionSettings(out PerforceConnectionSettings? connection))
        {
            return;
        }

        _connectionPool.DropConnection(connection!.Port, connection.User, connection.Client);
    }

    private Func<Task<bool>>? BuildAuthenticateAsync(PerforceConnectionSettings connection) =>
        LoginRequestCallback is null
            ? null
            : async () => await LoginRequestCallback(connection.Port, connection.User, connection.Client).ConfigureAwait(false);

    private void ApplyCurrentCommandGroup(PerforceCommandRequest request)
    {
        PerforceCommandGroupScope? scope = _currentCommandGroup.Value;
        if (scope is null)
        {
            return;
        }

        request.CommandGroupId = scope.GroupId;
        request.CommandGroupName = scope.GroupName;
    }

    private void RestoreCommandGroup(PerforceCommandGroupScope? previous)
    {
        _currentCommandGroup.Value = previous;
    }

    private static string BuildCommandGroupId(string groupName)
    {
        return $"{Guid.NewGuid():N}/{BuildCommandGroupSlug(groupName)}";
    }

    private static string BuildCommandGroupSlug(string groupName)
    {
        var builder = new StringBuilder(groupName.Length);
        bool previousWasSeparator = false;
        foreach (char value in groupName.Trim())
        {
            if (char.IsLetterOrDigit(value))
            {
                builder.Append(char.ToLowerInvariant(value));
                previousWasSeparator = false;
                continue;
            }

            if (!previousWasSeparator && builder.Length > 0)
            {
                builder.Append('-');
                previousWasSeparator = true;
            }
        }

        if (builder.Length > 0 && builder[^1] == '-')
        {
            builder.Length--;
        }

        return builder.Length == 0 ? "command-group" : builder.ToString();
    }

    private sealed class PerforceCommandGroupScope : IDisposable
    {
        private readonly PerforceService _owner;
        private readonly PerforceCommandGroupScope? _previous;
        private bool _disposed;

        public PerforceCommandGroupScope(
            PerforceService owner,
            PerforceCommandGroupScope? previous,
            string groupId,
            string groupName)
        {
            _owner = owner;
            _previous = previous;
            GroupId = groupId;
            GroupName = groupName;
        }

        public string GroupId { get; }
        public string GroupName { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _owner.RestoreCommandGroup(_previous);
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

    /// <summary>
    /// Parses <c>p4 diff2</c> output into structured per-file and per-hunk models.
    /// </summary>
    /// <param name="output">Raw <c>p4 diff2</c> text output.</param>
    /// <param name="numContext">Requested context line count for resulting diff models.</param>
    /// <returns>A list of parsed file diffs, excluding sections reported as identical.</returns>
    public static List<FileDiff> ParseDiff2Files(string output, int numContext)
        => PerforceDiffParser.ParseDiff2Files(output, numContext);

    /// <summary>
    /// Parses unified diff output into structured per-file and per-hunk models.
    /// </summary>
    /// <param name="output">Raw unified diff text output.</param>
    /// <param name="numContext">Requested context line count for resulting diff models.</param>
    /// <returns>A list of parsed file diffs.</returns>
    public static List<FileDiff> ParseDiffFiles(string output, int numContext)
        => PerforceDiffParser.ParseDiffFiles(output, numContext);

    /// <summary>
    /// Gets the file extension from a depot path, ignoring Perforce revision and changelist suffixes.
    /// </summary>
    /// <param name="depotPath">Depot path that may include <c>#rev</c> or <c>@change</c> suffixes.</param>
    /// <returns>The extension (including leading dot), or an empty string when none is present.</returns>
    public static string GetDepotExtension(string depotPath)
        => PerforceDiffParser.GetDepotExtension(depotPath);
}
