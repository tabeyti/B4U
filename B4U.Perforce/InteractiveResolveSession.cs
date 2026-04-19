using System.Diagnostics;
using System.Text;
using System.Text.Json;
using B4U.Perforce.Records;
using Serilog;

namespace B4U.Perforce;

/// <summary>
/// State machine states for an interactive resolve session.
/// </summary>
public enum ResolveSessionState
{
    /// <summary>Session is starting up and parsing initial output.</summary>
    Initializing,
    /// <summary>Session is ready for user commands (merge, accept, skip).</summary>
    Ready,
    /// <summary>External merge tool is running.</summary>
    MergeToolRunning,
    /// <summary>Merge tool exited, waiting for accept command.</summary>
    AwaitingAccept,
    /// <summary>File was successfully resolved.</summary>
    Completed,
    /// <summary>File was skipped or session was cancelled.</summary>
    Cancelled,
    /// <summary>An error occurred.</summary>
    Faulted
}

/// <summary>
/// Manages an interactive p4 resolve session for a single file using CLI.
/// This enables external merge tool integration by maintaining a live p4 process
/// that can receive commands (m, ae, s, etc.) via STDIN.
/// </summary>
/// <remarks>
/// <para>
/// This class is used ONLY for external merge tool workflows. Batch auto-resolve
/// operations continue to use the native API via PerforceServiceExtensions.Resolve.cs.
/// </para>
/// <para>
/// Uses <c>p4 -Mj resolve</c> for JSON output which is easier to parse than formatted text.
/// The session reads STDOUT line-by-line, parsing each JSON record and signaling state
/// changes via TaskCompletionSource when specific records are received (e.g., prompt records).
/// </para>
/// </remarks>
public sealed class InteractiveResolveSession : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILogger _logger;
    private readonly string _p4Executable;
    private readonly string _port;
    private readonly string _user;
    private readonly string _client;
    private readonly string? _password;
    private readonly string? _mergeTool;

    private Process? _process;
    private StreamWriter? _stdin;
    private Task? _stdoutReaderTask;
    private Task? _stderrReaderTask;
    private CancellationTokenSource _cts;
    private TaskCompletionSource<bool> _readyTcs;
    private TaskCompletionSource<bool>? _commandResponseTcs;

    private readonly StringBuilder _outputBuffer = new();
    private readonly object _stateLock = new();

    /// <summary>Event raised when session state changes.</summary>
    public event EventHandler<ResolveSessionState>? StateChanged;

    /// <summary>Event raised when diff chunk info is parsed from output.</summary>
    public event EventHandler<DiffChunkInfo>? DiffChunksReceived;

    /// <summary>Event raised when file stat info is received (level 0 data).</summary>
    public event EventHandler<string>? FileStatReceived;

    /// <summary>Event raised for each JSON record received.</summary>
    public event EventHandler<string>? OutputReceived;

    /// <summary>Event raised for each line of STDERR output.</summary>
    public event EventHandler<string>? ErrorReceived;

    /// <summary>Current session state.</summary>
    public ResolveSessionState State { get; private set; }

    /// <summary>Parsed diff chunk information, if available.</summary>
    public DiffChunkInfo? DiffChunks { get; private set; }

    /// <summary>File stat information text from the resolve session (level 0 data).</summary>
    public string? FileStatData { get; private set; }

    /// <summary>The depot file being resolved.</summary>
    public string DepotFile { get; }

    /// <summary>Error message if state is Faulted.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>All output captured during the session.</summary>
    public string CapturedOutput => _outputBuffer.ToString();

    /// <summary>
    /// Creates a new interactive resolve session for a single file.
    /// </summary>
    /// <param name="depotFile">The depot file path to resolve.</param>
    /// <param name="p4Executable">Path to p4 executable (usually "p4").</param>
    /// <param name="port">P4PORT value.</param>
    /// <param name="user">P4USER value.</param>
    /// <param name="client">P4CLIENT value.</param>
    /// <param name="password">Optional P4PASSWD value.</param>
    /// <param name="mergeTool">Optional path to merge tool (sets P4MERGE env var).</param>
    /// <param name="logger">Logger instance.</param>
    public InteractiveResolveSession(
        string depotFile,
        string p4Executable,
        string port,
        string user,
        string client,
        string? password,
        string? mergeTool,
        ILogger logger)
    {
        DepotFile = depotFile ?? throw new ArgumentNullException(nameof(depotFile));
        _p4Executable = p4Executable ?? throw new ArgumentNullException(nameof(p4Executable));
        _port = port ?? throw new ArgumentNullException(nameof(port));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _password = password;
        _mergeTool = mergeTool;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _cts = new CancellationTokenSource();
        _readyTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        State = ResolveSessionState.Initializing;
    }

    /// <summary>
    /// Starts the p4 resolve process and waits for it to be ready.
    /// </summary>
    /// <param name="timeoutSeconds">Timeout in seconds for initialization.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if session started successfully and is ready for commands.</returns>
    public async Task<bool> StartAsync(int timeoutSeconds = 30, CancellationToken cancellationToken = default)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = _p4Executable,
                Arguments = BuildArguments(),
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            // Set P4MERGE env var for this process only if configured
            if (!string.IsNullOrEmpty(_mergeTool))
            {
                startInfo.Environment["P4MERGE"] = _mergeTool;
                _logger.Debug("Set P4MERGE={MergeTool} for interactive session", _mergeTool);
            }

            // Set connection env vars
            startInfo.Environment["P4PORT"] = _port;
            startInfo.Environment["P4USER"] = _user;
            startInfo.Environment["P4CLIENT"] = _client;
            if (!string.IsNullOrEmpty(_password))
            {
                startInfo.Environment["P4PASSWD"] = _password;
            }

            _logger.Information("Starting interactive resolve session for {DepotFile}", DepotFile);
            _logger.Debug("Command: {FileName} {Arguments}", startInfo.FileName, startInfo.Arguments);

            _process = new Process { StartInfo = startInfo };
            _process.Start();
            _stdin = _process.StandardInput;
            _stdin.AutoFlush = true;

            // Start background readers
            _stdoutReaderTask = ReadStdoutAsync(_cts.Token);
            _stderrReaderTask = ReadStderrAsync(_cts.Token);

            // Wait for Ready state or timeout
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cts.Token);

            try
            {
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(timeoutSeconds), linkedCts.Token);
                var completedTask = await Task.WhenAny(_readyTcs.Task, timeoutTask);

                if (completedTask == timeoutTask)
                {
                    SetFaulted("Timeout waiting for p4 resolve to initialize");
                    return false;
                }

                return _readyTcs.Task.Result;
            }
            catch (OperationCanceledException)
            {
                SetState(ResolveSessionState.Cancelled);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to start interactive resolve session");
            SetFaulted($"Failed to start: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Sends 'm' command to launch the external merge tool.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token (no timeout - user may take a long time).</param>
    /// <returns>True if merge tool launched and exited normally.</returns>
    public async Task<bool> SendMergeAsync(CancellationToken cancellationToken = default)
    {
        if (State != ResolveSessionState.Ready)
        {
            throw new InvalidOperationException($"Cannot send merge in state {State}");
        }

        SetState(ResolveSessionState.MergeToolRunning);

        _logger.Information("Sending 'm' command to launch merge tool");
        await WriteCommandAsync("m");

        // p4 resolve doesn't send any message when the merge tool exits.
        // We need to monitor the merge tool process directly.
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cts.Token);

        try
        {
            // Wait for merge tool process to start and then exit
            bool mergeToolExited = await WaitForMergeToolExitAsync(linkedCts.Token);

            if (mergeToolExited)
            {
                _logger.Information("Merge tool exited, transitioning to AwaitingAccept");
                SetState(ResolveSessionState.AwaitingAccept);
                return true;
            }
            else
            {
                _logger.Warning("Could not detect merge tool process");
                // Still transition - user may have closed it before we could detect
                SetState(ResolveSessionState.AwaitingAccept);
                return true;
            }
        }
        catch (OperationCanceledException)
        {
            _logger.Warning("Merge tool wait was cancelled");
            SetState(ResolveSessionState.Cancelled);
            return false;
        }
    }

    /// <summary>
    /// Waits for the merge tool process to start and then exit.
    /// </summary>
    private async Task<bool> WaitForMergeToolExitAsync(CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_mergeTool))
        {
            _logger.Warning("No merge tool configured, cannot monitor process");
            return false;
        }

        // Get the executable name from the merge tool path
        string mergeToolName = Path.GetFileNameWithoutExtension(_mergeTool);
        _logger.Debug("Watching for merge tool process: {MergeToolName}", mergeToolName);

        // Poll for the merge tool process to appear
        Process? mergeProcess = null;
        int maxWaitMs = 10000; // Wait up to 10 seconds for process to start
        int pollIntervalMs = 100;
        int waited = 0;

        while (waited < maxWaitMs && !ct.IsCancellationRequested)
        {
            try
            {
                // Look for processes matching the merge tool name
                var processes = Process.GetProcessesByName(mergeToolName);
                if (processes.Length > 0)
                {
                    // Take the most recently started one (in case there are multiple)
                    mergeProcess = processes.OrderByDescending(p =>
                    {
                        try { return p.StartTime; }
                        catch { return DateTime.MinValue; }
                    }).First();

                    _logger.Information("Found merge tool process: {ProcessName} (PID {ProcessId})",
                        mergeProcess.ProcessName, mergeProcess.Id);
                    break;
                }

                // Dispose the process handles we didn't use
                foreach (var p in processes) p.Dispose();
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Error looking for merge tool process");
            }

            await Task.Delay(pollIntervalMs, ct);
            waited += pollIntervalMs;
        }

        if (mergeProcess == null)
        {
            _logger.Warning("Merge tool process not found after {WaitMs}ms", maxWaitMs);
            return false;
        }

        // Wait for the merge tool to exit
        try
        {
            _logger.Debug("Waiting for merge tool process to exit...");
            await mergeProcess.WaitForExitAsync(ct);
            _logger.Information("Merge tool process exited with code {ExitCode}", mergeProcess.ExitCode);
            return true;
        }
        finally
        {
            mergeProcess.Dispose();
        }
    }

    /// <summary>
    /// Sends 'ae' command to accept the edited merge result.
    /// </summary>
    /// <returns>True if file was resolved successfully.</returns>
    public async Task<bool> SendAcceptEditAsync()
    {
        if (State != ResolveSessionState.AwaitingAccept && State != ResolveSessionState.Ready)
        {
            throw new InvalidOperationException($"Cannot accept edit in state {State}");
        }

        // Create TCS that will be signaled when we receive a resolve result record
        _commandResponseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _logger.Information("Sending 'ae' command to accept edited result");
        await WriteCommandAsync("ae");

        // Wait for resolve result record
        try
        {
            await _commandResponseTcs.Task.WaitAsync(TimeSpan.FromSeconds(30), _cts.Token);
            return State == ResolveSessionState.Completed;
        }
        catch (TimeoutException)
        {
            _logger.Warning("Timeout waiting for resolve completion");
            return State == ResolveSessionState.Completed;
        }
    }

    /// <summary>
    /// Sends 's' command to skip this file.
    /// </summary>
    public async Task SendSkipAsync()
    {
        if (State == ResolveSessionState.Completed ||
            State == ResolveSessionState.Faulted ||
            State == ResolveSessionState.Cancelled)
        {
            return;
        }

        _commandResponseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _logger.Information("Sending 's' command to skip file");
        await WriteCommandAsync("s");

        // Wait briefly for skip confirmation
        try
        {
            await _commandResponseTcs.Task.WaitAsync(TimeSpan.FromSeconds(5), _cts.Token);
        }
        catch (TimeoutException)
        {
            // Skip may not produce output, just set state
        }

        SetState(ResolveSessionState.Cancelled);
    }

    /// <summary>
    /// Sends 'am' command to auto-merge (merge where possible, skip conflicts).
    /// </summary>
    /// <returns>True if file was resolved successfully.</returns>
    public async Task<bool> SendAcceptMergeAsync()
    {
        if (State != ResolveSessionState.Ready)
        {
            throw new InvalidOperationException($"Cannot accept merge in state {State}");
        }

        // Create TCS that will be signaled when we receive a resolve result record
        _commandResponseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _logger.Information("Sending 'am' command to auto-merge");
        await WriteCommandAsync("am");

        try
        {
            await _commandResponseTcs.Task.WaitAsync(TimeSpan.FromSeconds(30), _cts.Token);
            return State == ResolveSessionState.Completed;
        }
        catch (TimeoutException)
        {
            _logger.Warning("Timeout waiting for resolve completion");
            return State == ResolveSessionState.Completed;
        }
    }

    /// <summary>
    /// Sends 'ay' or 'at' for quick accept without merge tool.
    /// </summary>
    /// <param name="acceptYours">True for 'ay' (accept yours), false for 'at' (accept theirs).</param>
    /// <returns>True if file was resolved successfully.</returns>
    public async Task<bool> SendAcceptAsync(bool acceptYours)
    {
        if (State != ResolveSessionState.Ready)
        {
            throw new InvalidOperationException($"Cannot accept in state {State}");
        }

        // Create TCS that will be signaled when we receive a resolve result record
        _commandResponseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        string command = acceptYours ? "ay" : "at";
        _logger.Information("Sending '{Command}' command", command);
        await WriteCommandAsync(command);

        try
        {
            await _commandResponseTcs.Task.WaitAsync(TimeSpan.FromSeconds(30), _cts.Token);
            return State == ResolveSessionState.Completed;
        }
        catch (TimeoutException)
        {
            _logger.Warning("Timeout waiting for resolve completion");
            return State == ResolveSessionState.Completed;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _logger.Debug("Disposing interactive resolve session for {DepotFile}", DepotFile);

        await _cts.CancelAsync();

        if (_process is { HasExited: false })
        {
            try
            {
                // Try graceful skip first
                if (_stdin != null)
                {
                    await _stdin.WriteLineAsync("s");
                    await _stdin.FlushAsync();
                }

                // Give it a moment to exit gracefully
                using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
                try
                {
                    await _process.WaitForExitAsync(timeoutCts.Token);
                }
                catch (OperationCanceledException)
                {
                    // Timeout - force kill
                    _logger.Warning("Force killing p4 resolve process");
                    _process.Kill(entireProcessTree: true);
                }
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Error during graceful shutdown, force killing");
                try
                {
                    _process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Best effort
                }
            }
        }

        _stdin?.Dispose();
        _process?.Dispose();
        _cts.Dispose();
    }

    private string BuildArguments()
    {
        // Use -Mj for JSON output (one JSON object per line) which is easier to parse
        // Note: We don't pass -c/-p/-u here because we set them via environment variables
        // This avoids quoting issues with special characters in passwords
        return $"-Mj resolve \"{DepotFile}\"";
    }

    private async Task WriteCommandAsync(string command)
    {
        if (_stdin == null || _process == null || _process.HasExited)
        {
            _logger.Warning("Cannot write command '{Command}' - process not available", command);
            return;
        }

        _logger.Debug("Writing command to p4 resolve: {Command}", command);
        await _stdin.WriteLineAsync(command);
        await _stdin.FlushAsync();
    }

    private async Task ReadStdoutAsync(CancellationToken ct)
    {
        if (_process == null) return;

        try
        {
            using var reader = _process.StandardOutput;
            while (!ct.IsCancellationRequested)
            {
                // ReadLineAsync will return when a line is available or null on EOF
                // With -Mj, each JSON record is on its own line
                string? line = await reader.ReadLineAsync(ct);
                if (line == null)
                {
                    // EOF - process exited
                    _logger.Debug("STDOUT EOF reached");
                    HandleProcessExit();
                    break;
                }

                // Process each JSON line as it arrives - this won't block
                ProcessJsonLine(line);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on cancellation
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Error reading STDOUT");
        }
    }

    private async Task ReadStderrAsync(CancellationToken ct)
    {
        if (_process == null) return;

        try
        {
            using var reader = _process.StandardError;
            while (!ct.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(ct);
                if (line == null)
                {
                    break;
                }

                _logger.Debug("STDERR: {Line}", line);
                lock (_stateLock)
                {
                    _outputBuffer.AppendLine($"[ERR] {line}");
                }
                ErrorReceived?.Invoke(this, line);

                // Check for error patterns
                if (line.Contains("no file(s) to resolve", StringComparison.OrdinalIgnoreCase))
                {
                    SetFaulted("No files to resolve");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on cancellation
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Error reading STDERR");
        }
    }

    /// <summary>
    /// Processes a single JSON line from p4 -Mj resolve output.
    /// </summary>
    /// <remarks>
    /// With <c>p4 -Mj resolve</c>, all output is formatted as:
    /// <code>{"data": "...", "level": X}</code>
    /// The level indicates the message type:
    /// <list type="bullet">
    /// <item><description>Level 0: File stat info</description></item>
    /// <item><description>Level 34: Diff chunk summary (signals session is ready)</description></item>
    /// <item><description>Other levels: Various info/error messages</description></item>
    /// </list>
    /// There is no prompt record - we signal ready after receiving level 34.
    /// </remarks>
    private void ProcessJsonLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        _logger.Debug("JSON: {Line}", line);
        lock (_stateLock)
        {
            _outputBuffer.AppendLine(line);
        }
        OutputReceived?.Invoke(this, line);

        try
        {
            var record = JsonSerializer.Deserialize<ResolveMessageRecord>(line, JsonOptions);
            if (record == null)
            {
                _logger.Warning("Failed to parse JSON record: {Line}", line);
                return;
            }

            // Route based on level
            if (record.IsFileStat)
            {
                ProcessFileStatRecord(record);
            }
            else if (record.IsDiffChunks)
            {
                ProcessDiffChunksRecord(record);
            }
            else
            {
                // Other levels - check for resolution/error messages
                ProcessOtherRecord(record);
            }
        }
        catch (JsonException ex)
        {
            _logger.Warning(ex, "Failed to parse JSON: {Line}", line);
        }
    }

    /// <summary>
    /// Processes a level 0 record (file stat info).
    /// </summary>
    private void ProcessFileStatRecord(ResolveMessageRecord record)
    {
        // Level 0 contains file info in the data field as text
        // e.g., "//depot/path/file.cpp - merging //depot/path/file.cpp#10,#11"
        FileStatData = record.Data;
        _logger.Information("Received file stat (level 0): {Data}", record.Data);
        FileStatReceived?.Invoke(this, record.Data);
    }

    /// <summary>
    /// Processes a level 34 record (diff chunks summary).
    /// This signals that the session is ready for commands.
    /// </summary>
    private void ProcessDiffChunksRecord(ResolveMessageRecord record)
    {
        // Parse diff chunks from the data field
        var chunks = record.TryParseDiffChunks();
        if (chunks != null)
        {
            DiffChunks = chunks;
            _logger.Information("Parsed diff chunks: {DiffChunks}", DiffChunks);
            DiffChunksReceived?.Invoke(this, DiffChunks);
        }

        // Level 34 (diff chunks) signals the session is ready for input
        // There is no separate prompt record in -Mj output
        if (State == ResolveSessionState.Initializing)
        {
            _logger.Information("Session ready after receiving diff chunks");
            SetState(ResolveSessionState.Ready);
            _readyTcs.TrySetResult(true);
        }
        else if (State == ResolveSessionState.MergeToolRunning)
        {
            // Merge tool exited, we got diff chunks again
            _logger.Information("Merge tool exited, diff chunks received");
            _commandResponseTcs?.TrySetResult(true);
        }
    }

    /// <summary>
    /// Processes other level records (resolution messages, errors, etc.).
    /// </summary>
    private void ProcessOtherRecord(ResolveMessageRecord record)
    {
        string data = record.Data;
        _logger.Debug("Received level {Level} record: {Data}", record.Level, data);

        if (string.IsNullOrEmpty(data))
            return;

        // Check for resolution completion messages
        if (data.Contains(" - copy from ", StringComparison.OrdinalIgnoreCase) ||
            data.Contains(" - merged ", StringComparison.OrdinalIgnoreCase))
        {
            _logger.Information("File was resolved: {Data}", data);
            SetState(ResolveSessionState.Completed);
            _commandResponseTcs?.TrySetResult(true);
        }
        else if (data.Contains(" - resolve skipped", StringComparison.OrdinalIgnoreCase))
        {
            _logger.Information("File was skipped");
            SetState(ResolveSessionState.Cancelled);
            _commandResponseTcs?.TrySetResult(true);
        }
        // Check for error messages
        else if (data.Contains("no file(s) to resolve", StringComparison.OrdinalIgnoreCase))
        {
            SetFaulted("No files to resolve");
        }
        else if (record.Level >= 3)
        {
            // High level typically indicates errors
            _logger.Warning("Error from p4 (level {Level}): {Data}", record.Level, data);
            SetFaulted(data);
        }
    }

    private void HandleProcessExit()
    {
        if (_process == null) return;

        int exitCode = _process.ExitCode;
        _logger.Debug("p4 resolve process exited with code {ExitCode}", exitCode);

        if (State == ResolveSessionState.Initializing)
        {
            // Process exited before we got ready
            SetFaulted($"Process exited unexpectedly with code {exitCode}");
            _readyTcs.TrySetResult(false);
        }
        else if (State != ResolveSessionState.Completed && State != ResolveSessionState.Cancelled)
        {
            // Unexpected exit
            if (exitCode == 0)
            {
                SetState(ResolveSessionState.Completed);
            }
            else
            {
                SetFaulted($"Process exited with code {exitCode}");
            }
        }

        // Signal any waiting command
        _commandResponseTcs?.TrySetResult(State == ResolveSessionState.Completed);
    }

    private void SetState(ResolveSessionState newState)
    {
        if (State == newState) return;

        _logger.Debug("Session state: {OldState} -> {NewState}", State, newState);
        State = newState;
        StateChanged?.Invoke(this, newState);
    }

    private void SetFaulted(string error)
    {
        _logger.Warning("Session faulted: {Error}", error);
        ErrorMessage = error;
        SetState(ResolveSessionState.Faulted);
        _readyTcs.TrySetResult(false);
        _commandResponseTcs?.TrySetResult(false);
    }
}
