using System.Text.Json;
using B4U.Perforce.Models;
using Serilog;

namespace B4U.Perforce.Execution;

internal sealed class DiagnosticPerforceCommandSession
{
    private const string CaptureDirectoryVariable = "B4U_DIAGNOSTIC_CAPTURE_DIR";
    private const string ReplayDirectoryVariable = "B4U_DIAGNOSTIC_REPLAY_DIR";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly object _sync = new();
    private readonly ILogger _logger;
    private readonly PerforceCommandTextFormatter _formatter;
    private readonly string? _captureDirectory;
    private readonly IReadOnlyList<string> _replayFiles;
    private int _captureSequence;
    private int _replaySequence;

    public DiagnosticPerforceCommandSession(ILogger logger, PerforceCommandTextFormatter formatter)
    {
        _logger = logger;
        _formatter = formatter;

        string? captureRoot = Environment.GetEnvironmentVariable(CaptureDirectoryVariable);
        if (!string.IsNullOrWhiteSpace(captureRoot))
        {
            _captureDirectory = Path.Combine(Path.GetFullPath(captureRoot), "perforce");
            Directory.CreateDirectory(_captureDirectory);
        }

        string? replayRoot = Environment.GetEnvironmentVariable(ReplayDirectoryVariable);
        if (!string.IsNullOrWhiteSpace(replayRoot))
        {
            string replayDirectory = Path.Combine(Path.GetFullPath(replayRoot), "perforce");
            if (Directory.Exists(replayDirectory))
            {
                _replayFiles = Directory
                    .GetFiles(replayDirectory, "*.json", SearchOption.TopDirectoryOnly)
                    .OrderBy(static x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            else
            {
                _replayFiles = [];
                _logger.Warning("Perforce diagnostic replay directory does not exist: {ReplayDirectory}", replayDirectory);
            }
        }
        else
        {
            _replayFiles = [];
        }
    }

    public bool IsCaptureEnabled => _captureDirectory != null;

    public bool IsReplayEnabled => _replayFiles.Count > 0;

    public PerforceCommandResult Replay(PerforceCommandRequest request)
    {
        DiagnosticPerforceCommandEntry entry;
        lock (_sync)
        {
            if (_replaySequence >= _replayFiles.Count)
            {
                throw new InvalidOperationException(
                    $"Perforce diagnostic replay is exhausted before command '{request.Command}'.");
            }

            string file = _replayFiles[_replaySequence++];
            string json = File.ReadAllText(file);
            entry = JsonSerializer.Deserialize<DiagnosticPerforceCommandEntry>(json, JsonOptions)
                ?? throw new InvalidOperationException($"Invalid Perforce diagnostic replay entry: {file}");
        }

        if (!Matches(entry.Request, request))
        {
            _logger.Warning(
                "Perforce diagnostic replay command mismatch. Expected={Expected}; Actual={Actual}",
                entry.Request.CommandText,
                _formatter.BuildSanitizedCommandText(request.Command, request.Args));
        }

        return entry.Result.ToResult();
    }

    public void Capture(PerforceCommandRequest request, PerforceCommandResult result)
    {
        if (_captureDirectory == null)
        {
            return;
        }

        try
        {
            int sequence = Interlocked.Increment(ref _captureSequence);
            var entry = new DiagnosticPerforceCommandEntry
            {
                Sequence = sequence,
                CapturedAtUtc = DateTime.UtcNow,
                Request = DiagnosticPerforceCommandRequest.From(request, _formatter),
                Result = DiagnosticPerforceCommandResult.From(result)
            };

            string safeCommand = MakeSafeFileName(request.Command);
            string path = Path.Combine(_captureDirectory, $"{sequence:D6}-{safeCommand}.json");
            string json = JsonSerializer.Serialize(entry, JsonOptions);
            File.WriteAllText(path, json);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to capture Perforce diagnostic command result");
        }
    }

    private static bool Matches(DiagnosticPerforceCommandRequest expected, PerforceCommandRequest actual)
    {
        if (!string.Equals(expected.Command, actual.Command, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (expected.OutputMode != actual.OutputMode.ToString()
            || expected.Args.Count != actual.Args.Count)
        {
            return false;
        }

        for (int i = 0; i < expected.Args.Count; i++)
        {
            if (!string.Equals(expected.Args[i], actual.Args[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static string MakeSafeFileName(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        var chars = new char[value.Length];
        for (int i = 0; i < value.Length; i++)
        {
            chars[i] = invalid.Contains(value[i]) ? '_' : value[i];
        }

        return new string(chars);
    }
}

internal sealed class DiagnosticPerforceCommandExecutor : IPerforceCommandExecutor
{
    private readonly IPerforceCommandExecutor _inner;
    private readonly DiagnosticPerforceCommandSession _session;

    public DiagnosticPerforceCommandExecutor(
        IPerforceCommandExecutor inner,
        DiagnosticPerforceCommandSession session)
    {
        _inner = inner;
        _session = session;
    }

    public bool TryCancel(Guid commandId) => _inner.TryCancel(commandId);

    public void ResetConnection(PerforceConnectionSettings connection) => _inner.ResetConnection(connection);

    public async Task<PerforceCommandResult> ExecuteAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_session.IsReplayEnabled)
        {
            return _session.Replay(request);
        }

        PerforceCommandResult result = await _inner.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
        _session.Capture(request, result);
        return result;
    }
}

internal sealed record DiagnosticPerforceCommandEntry
{
    public int Sequence { get; init; }
    public DateTime CapturedAtUtc { get; init; }
    public DiagnosticPerforceCommandRequest Request { get; init; } = new();
    public DiagnosticPerforceCommandResult Result { get; init; } = new();
}

internal sealed record DiagnosticPerforceCommandRequest
{
    public string Command { get; init; } = string.Empty;
    public IReadOnlyList<string> Args { get; init; } = [];
    public string CommandText { get; init; } = string.Empty;
    public string ConnectionKey { get; init; } = string.Empty;
    public string Transport { get; init; } = string.Empty;
    public string OutputMode { get; init; } = string.Empty;
    public string ProgressMode { get; init; } = string.Empty;
    public bool HasInputProvider { get; init; }

    public static DiagnosticPerforceCommandRequest From(
        PerforceCommandRequest request,
        PerforceCommandTextFormatter formatter) =>
        new()
        {
            Command = request.Command,
            Args = request.Args.ToList(),
            CommandText = formatter.BuildSanitizedCommandText(request.Command, request.Args),
            ConnectionKey = formatter.BuildConnectionKey(request.Connection),
            Transport = request.Transport.ToString(),
            OutputMode = request.OutputMode.ToString(),
            ProgressMode = request.ProgressMode.ToString(),
            HasInputProvider = request.InputProvider != null
        };
}

internal sealed record DiagnosticPerforceCommandResult
{
    public bool Success { get; init; }
    public bool WasCancelled { get; init; }
    public int? ExitCode { get; init; }
    public string? Output { get; init; }
    public string? ErrorOutput { get; init; }
    public IReadOnlyList<JsonElement> Records { get; init; } = [];
    public IReadOnlyList<string> WarningMessages { get; init; } = [];

    public static DiagnosticPerforceCommandResult From(PerforceCommandResult result) =>
        new()
        {
            Success = result.Success,
            WasCancelled = result.WasCancelled,
            ExitCode = result.ExitCode,
            Output = result.Output,
            ErrorOutput = result.ErrorOutput,
            Records = result.Records.ToList(),
            WarningMessages = result.WarningMessages.ToList()
        };

    public PerforceCommandResult ToResult() =>
        new()
        {
            Success = Success,
            WasCancelled = WasCancelled,
            ExitCode = ExitCode,
            Output = Output,
            ErrorOutput = ErrorOutput,
            Records = Records.ToList(),
            WarningMessages = WarningMessages.ToList()
        };
}
