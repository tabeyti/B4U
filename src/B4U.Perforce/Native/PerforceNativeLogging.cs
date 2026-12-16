using System.Diagnostics;
using System.Linq;
using System.Threading;
using Serilog;

namespace B4U.Perforce.Native;

/// <summary>
/// Runtime options controlling diagnostic logging for the native Perforce bridge.
/// </summary>
public sealed class PerforceNativeLoggingOptions
{
    /// <summary>
    /// Enables native diagnostics.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Includes raw native payloads when available.
    /// </summary>
    public bool IncludeRawPayloads { get; set; }

    /// <summary>
    /// Maximum payload length captured in logs.
    /// </summary>
    public int MaxPayloadLength { get; set; } = 2048;
}

internal sealed class PerforceNativeCommandLogger
{
    private const int CommandPreviewMaxArgs = 24;
    private readonly ILogger _logger;
    private readonly PerforceNativeLoggingOptions _options;
    private readonly Guid _commandId;
    private readonly string _nativeEntryPointName;
    private readonly string _commandText;
    private readonly string _connectionKey;
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private int _outputCallbackCount;
    private int _progressCallbackCount;

    public PerforceNativeCommandLogger(
        ILogger logger,
        PerforceNativeLoggingOptions options,
        Guid commandId,
        string nativeEntryPointName,
        string commandText,
        string connectionKey)
    {
        _logger = logger.ForContext("NativeCommandId", commandId);
        _options = options;
        _commandId = commandId;
        _nativeEntryPointName = nativeEntryPointName;
        _commandText = commandText;
        _connectionKey = connectionKey;
    }

    private bool Enabled => _options.Enabled;
    private bool IncludeRawPayloads => _options.Enabled && _options.IncludeRawPayloads;

    public void LogStart()
    {
        if (!Enabled)
        {
            return;
        }

        _logger.Information(
            "Native command start {EntryPoint} {ConnectionKey} {CommandText}",
            _nativeEntryPointName,
            _connectionKey,
            _commandText);
    }

    public void LogInvokeReturned(int rc)
    {
        if (!Enabled)
        {
            return;
        }

        _logger.Debug(
            "Native command invoke returned rc={ReturnCode} after {ElapsedMs} ms",
            rc,
            _stopwatch.ElapsedMilliseconds);
    }

    public void LogOutputEnvelope(string? code, string payload)
    {
        Interlocked.Increment(ref _outputCallbackCount);
        if (!IncludeRawPayloads)
        {
            return;
        }

        _logger.Debug(
            "Native output callback #{OutputCallbackCount} code={Code} payload={Payload}",
            _outputCallbackCount,
            code ?? "<null>",
            Truncate(payload));
    }

    public void LogProgressUpdate(PerforceProgressUpdate update, string payload)
    {
        int count = Interlocked.Increment(ref _progressCallbackCount);
        if (!Enabled)
        {
            return;
        }

        if (IncludeRawPayloads)
        {
            _logger.Information(
                "Native progress #{ProgressCallbackCount} type={Type} units={Units} current={Current} total={Total} fileSize={FileSize} done={Done} fail={Fail} description=\"{Description}\" payload={Payload}",
                count,
                update.Type,
                update.Units,
                update.Current,
                update.Total,
                update.FileSize,
                update.Done,
                update.Fail,
                update.Description,
                Truncate(payload));
            return;
        }

        _logger.Information(
            "Native progress #{ProgressCallbackCount} type={Type} units={Units} current={Current} total={Total} fileSize={FileSize} done={Done} fail={Fail} description=\"{Description}\"",
            count,
            update.Type,
            update.Units,
            update.Current,
            update.Total,
            update.FileSize,
            update.Done,
            update.Fail,
            update.Description);
    }

    public void LogWarning(string message)
    {
        if (!Enabled)
        {
            return;
        }

        _logger.Warning("Native warning: {Message}", message);
    }

    public void LogInputRequested()
    {
        if (!Enabled)
        {
            return;
        }

        _logger.Information("Native input callback requested");
    }

    public void LogCallbackException(Exception ex, string source)
    {
        if (!Enabled)
        {
            return;
        }

        _logger.Error(ex, "Native callback exception in {Source}", source);
    }

    public void LogCompletion(int resultCount, int warningCount, Exception? capturedException)
    {
        if (!Enabled)
        {
            return;
        }

        _logger.Information(
            "Native command complete after {ElapsedMs} ms outputCallbacks={OutputCallbackCount} progressCallbacks={ProgressCallbackCount} results={ResultCount} warnings={WarningCount} callbackException={CallbackException}",
            _stopwatch.ElapsedMilliseconds,
            _outputCallbackCount,
            _progressCallbackCount,
            resultCount,
            warningCount,
            capturedException?.GetType().Name ?? "None");
    }

    private string Truncate(string payload)
    {
        if (payload.Length <= _options.MaxPayloadLength)
        {
            return payload;
        }

        return payload[.._options.MaxPayloadLength] + "...";
    }

    public static string BuildConnectionKey(string port, string user, string client) =>
        $"{port}|{user}|{client}";

    public static string BuildCommandText(string command, string[] args)
    {
        if (args.Length == 0)
        {
            return command;
        }

        int includedArgs = Math.Min(args.Length, CommandPreviewMaxArgs);
        var previewArgs = new string[includedArgs + (args.Length > includedArgs ? 1 : 0)];
        for (int i = 0; i < includedArgs; i++)
        {
            previewArgs[i] = QuoteIfNeeded(args[i]);
        }

        if (args.Length > includedArgs)
        {
            previewArgs[^1] = QuoteIfNeeded($"... [{args.Length - includedArgs} more args]");
        }

        return $"{command} {string.Join(" ", previewArgs)}";
    }

    private static string QuoteIfNeeded(string value) =>
        value.IndexOfAny([' ', '\t', '"']) >= 0
            ? $"\"{value.Replace("\"", "\\\"", StringComparison.Ordinal)}\""
            : value;
}
