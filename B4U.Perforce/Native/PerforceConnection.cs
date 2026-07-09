using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using B4U.Perforce.Models;
using Serilog;

namespace B4U.Perforce.Native;

/// <summary>Exception raised for any Perforce-side error or prompt.</summary>
public sealed class PerforceException : Exception
{
   public int Severity { get; }
   public int Generic { get; }

   public PerforceException(string msg, int severity = 0, int generic = 0)
       : base(msg) { Severity = severity; Generic = generic; }
}

/// <summary>
/// Progress update emitted by the native Perforce bridge.
/// </summary>
public sealed class PerforceProgressUpdate
{
    public int Type { get; init; }
    public int Units { get; init; }
    public long Total { get; init; }
    public long Current { get; init; }
    public long FileSize { get; init; }
    public bool Done { get; init; }
    public int Fail { get; init; }
    public string Description { get; init; } = string.Empty;
}

public sealed class PerforceConnection : IDisposable
{
   /* =======  native glue  ======================================= */

   public  static class Native
   {
       private const string Dll = "Native/perforce_native";

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern IntPtr p4_open(
           string? port, string? user, string? client, string? passwd,
           out IntPtr errOut);

       [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
       public delegate void P4OutputCb(IntPtr jsonUtf8, IntPtr userData);

       [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
       public delegate void P4InputCb(IntPtr buffer, int maxLen, IntPtr userData);

       [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
       public delegate void P4ProgressCb(IntPtr jsonUtf8, IntPtr userData);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_run(
           IntPtr handle,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           IntPtr userData);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern void p4_close(IntPtr handle);

       // Connection Pool API
       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern IntPtr p4_pool_create();

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern void p4_configure_logging(
           int enabled,
           int includePayloads,
           string? logFilePath);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_run_async(
           IntPtr poolHandle,
           string? port, string? user, string? client, string? password,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           IntPtr userData);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_run_raw_async(
           IntPtr poolHandle,
           string? port, string? user, string? client, string? password,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           IntPtr userData);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_run_with_input_async(
           IntPtr poolHandle,
           string? port, string? user, string? client, string? password,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           P4InputCb inputCb,
           IntPtr userData);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern void p4_pool_destroy(IntPtr poolHandle);

       // Extended pool API with caller-provided request ID for cancellation support
       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_run_async_ex(
           IntPtr poolHandle,
           string? port, string? user, string? client, string? password,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           IntPtr userData,
           ulong requestId);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_run_async_with_progress_ex(
           IntPtr poolHandle,
           string? port, string? user, string? client, string? password,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           P4ProgressCb progressCb,
           IntPtr userData,
           ulong requestId);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_run_raw_async_ex(
           IntPtr poolHandle,
           string? port, string? user, string? client, string? password,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           IntPtr userData,
           ulong requestId);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_run_with_input_async_ex(
           IntPtr poolHandle,
           string? port, string? user, string? client, string? password,
           string cmd,
           int argc,
           IntPtr[] argv,
           P4OutputCb cb,
           P4InputCb inputCb,
           IntPtr userData,
           ulong requestId);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_cancel(IntPtr poolHandle, ulong requestId);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_pool_drop_connection(
           IntPtr poolHandle,
           string? port,
           string? user,
           string? client);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern int p4_get_ticket(
           string? port,
           string? user,
           string? ticketFilePath,
           out IntPtr ticketOut,
           out IntPtr errOut);

       [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
       public static extern void p4_free_string(IntPtr ptr);
   }

   /* =======  state  ============================================= */

   private readonly IntPtr _h;
   private readonly object _runLock = new();        // p4api handle is not thread-safe

   /* ----- ctor / dtor ------------------------------------------- */

   public PerforceConnection(
       string port,
       string user,
       string client,
       string? password = null)
   {
       IntPtr err;
       _h = Native.p4_open(port, user, client, password, out err);
       if (_h == IntPtr.Zero)
           throw new InvalidOperationException(
               Marshal.PtrToStringUTF8(err) ?? "<p4_open failed>");
   }

   public void Dispose()
   {
       if (_h != IntPtr.Zero) Native.p4_close(_h);
   }

   /* =======  synchronous API  =================================== */

   public IReadOnlyList<JsonElement> Run(string cmd, params string[] args)
   {
       lock (_runLock)
       {
           var results = new List<JsonElement>();
           var warnings = new List<string>();
           Exception? captured = null;

           // marshal argv
           IntPtr[] native = new IntPtr[args.Length];
           for (int i = 0; i < args.Length; ++i)
               native[i] = Marshal.StringToHGlobalAnsi(args[i]);

           var state = new CallbackState(results, warnings, ex => captured = ex);
           var gch = GCHandle.Alloc(state);

           try
           {
               int rc = Native.p4_run(
                   _h,
                   cmd,
                   native.Length,
                   native,
                   Callback,
                   (IntPtr)gch);

               if (rc != 0)
                   throw new InvalidOperationException($"p4_run returned {rc}");

               if (captured is not null) throw captured;

               return results;
           }
           finally
           {
               foreach (IntPtr p in native) Marshal.FreeHGlobal(p);
               if (gch.IsAllocated) gch.Free();
           }
       }
   }

   /* =======  async helper  ====================================== */

   public Task<IReadOnlyList<JsonElement>> RunAsync(string cmd, params string[] args) =>
       Task.Run(() => Run(cmd, args));

   /* =======  callback plumbing  ================================= */

   internal sealed class CallbackState
   {
       public readonly List<JsonElement> Sink;
       public readonly List<string> Warnings;
       private readonly Action<Exception> _signalError;
       private readonly Action<PerforceProgressUpdate>? _signalProgress;
       private readonly Action<JsonElement>? _signalOutput;
       private readonly bool _collectOutput;
       private readonly PerforceNativeCommandLogger? _nativeLogger;

       public CallbackState(
           List<JsonElement> sink,
           List<string> warnings,
           Action<Exception> signalError,
           Action<PerforceProgressUpdate>? signalProgress = null,
           Action<JsonElement>? signalOutput = null,
           bool collectOutput = true,
           PerforceNativeCommandLogger? nativeLogger = null)
       {
           Sink = sink;
           Warnings = warnings;
           _signalError = signalError;
           _signalProgress = signalProgress;
           _signalOutput = signalOutput;
           _collectOutput = collectOutput;
           _nativeLogger = nativeLogger;
       }

       public void Error(Exception ex)
       {
           _nativeLogger?.LogCallbackException(ex, "managed-callback");
           _signalError(ex);
       }

       public void Warning(string message)
       {
           if (!string.IsNullOrWhiteSpace(message))
           {
               Warnings.Add(message);
               _nativeLogger?.LogWarning(message);
           }
       }

       public void RecordOutputEnvelope(string? code, string payload) => _nativeLogger?.LogOutputEnvelope(code, payload);

       public void Output(JsonElement output)
       {
           JsonElement cloned = output.Clone();
           if (_collectOutput)
           {
               Sink.Add(cloned);
           }

           _signalOutput?.Invoke(cloned);
       }

       public void Progress(PerforceProgressUpdate update, string payload)
       {
           _nativeLogger?.LogProgressUpdate(update, payload);
           _signalProgress?.Invoke(update);
       }

       public void InputRequested() => _nativeLogger?.LogInputRequested();
    }

   public static void Callback(IntPtr jsonUtf8, IntPtr userData)
   {
       CallbackState? state = null;
       try
       {
           string json = Marshal.PtrToStringUTF8(jsonUtf8) ?? string.Empty;
           if (!TryGetCallbackState(userData, out state))
           {
               return;
           }

           using var doc = JsonDocument.Parse(json);
           var root = doc.RootElement;
           string code = root.GetProperty("code").GetString() ?? "";
           state.RecordOutputEnvelope(code, json);

           switch (code)
           {
               case "stat":
               case "info":
               case "text":
                   state.Output(root.GetProperty("data"));     // common envelope: return payload only
                   break;

               case "prompt":
                   // Native layer sends { code: "prompt", message: "...", noEcho: "true|false" }
                   // Older paths might use { code: "prompt", data: "..." }
                   {
                       string msg =
                           (root.TryGetProperty("data", out var d) ? d.GetString() : null)
                           ?? (root.TryGetProperty("message", out var m) ? m.GetString() : null)
                           ?? "Server requested input";
                       state.Error(new PerforceException(msg));
                   }
                   break;

               case "input":
                   // Informational record emitted before InputData; nothing to return or error on.
                   // Ignore this record to avoid disrupting the flow.
                   break;

               case "error":
                   // Perforce uses the 'error' envelope for info/warn as well. Use severity to decide.
                   // E_INFO=1, E_WARN=2, E_FAILED=3, E_FATAL=4
                   {
                       int sevVal = root.TryGetProperty("severity", out var sev) ? ParseInt(sev) : 0;
                       if (json.Contains("no such file(s)")) break; // benign, ignore

                       if (sevVal >= 3)
                       {
                           // Failed/Fatal -> raise exception
                           state.Error(new PerforceException(
                               root.GetProperty("data").GetString() ?? "Perforce error",
                               severity: sevVal,
                               generic: root.TryGetProperty("generic", out var gen) ? ParseInt(gen) : 0));
                       }
                       else if (sevVal == 2)
                       {
                           state.Warning(root.GetProperty("data").GetString() ?? "Perforce warning");
                       }
                       else
                       {
                           // Info -> treat as normal output text
                           state.Output(root.GetProperty("data"));
                       }
                   }
                   break;

               default:
                   state.Error(new InvalidOperationException($"Unknown record code '{code}'"));
                   break;
           }
       }
       catch (Exception ex)
       {
           state?.Error(ex);
       }
   }

   static int ParseInt(JsonElement e)
   {
       return e.ValueKind switch
       {
           JsonValueKind.Number => e.GetInt32(),
           JsonValueKind.String when int.TryParse(e.GetString(), out var n) => n,
           _ => 0
       };
   }

   static long ParseLong(JsonElement e)
   {
       return e.ValueKind switch
       {
           JsonValueKind.Number => e.GetInt64(),
           JsonValueKind.String when long.TryParse(e.GetString(), out var n) => n,
           _ => 0L
       };
   }

   static bool ParseBool(JsonElement e)
   {
       return e.ValueKind switch
       {
           JsonValueKind.True => true,
           JsonValueKind.False => false,
           JsonValueKind.String when bool.TryParse(e.GetString(), out var b) => b,
           JsonValueKind.Number => e.GetInt32() != 0,
           _ => false
       };
   }

   public static void ProgressCallback(IntPtr jsonUtf8, IntPtr userData)
   {
       CallbackState? state = null;
       try
       {
           string json = Marshal.PtrToStringUTF8(jsonUtf8) ?? string.Empty;
           if (!TryGetCallbackState(userData, out state))
           {
               return;
           }

           using var doc = JsonDocument.Parse(json);
           JsonElement root = doc.RootElement;
           JsonElement payload = root;

           if (root.TryGetProperty("code", out JsonElement code)
               && string.Equals(code.GetString(), "progress", StringComparison.Ordinal)
               && root.TryGetProperty("data", out JsonElement data))
           {
               payload = data;
           }
           
           var update = new PerforceProgressUpdate
           {
               Type = payload.TryGetProperty("type", out JsonElement type) ? ParseInt(type) : 0,
               Units = payload.TryGetProperty("units", out JsonElement units) ? ParseInt(units) : 0,
               Total = payload.TryGetProperty("total", out JsonElement total) ? ParseLong(total) : 0,
               Current = payload.TryGetProperty("current", out JsonElement current) ? ParseLong(current) : 0,
               FileSize = payload.TryGetProperty("fileSize", out JsonElement fileSize) ? ParseLong(fileSize) : 0,
               Done = payload.TryGetProperty("done", out JsonElement done) && ParseBool(done),
               Fail = payload.TryGetProperty("fail", out JsonElement fail) ? ParseInt(fail) : 0,
               Description = payload.TryGetProperty("description", out JsonElement description)
                   ? description.GetString() ?? string.Empty
                   : string.Empty
           };

           state.Progress(update, json);
       }
       catch (Exception ex)
       {
           state?.Error(ex);
       }
   }

   private static bool TryGetCallbackState(IntPtr userData, [NotNullWhen(true)] out CallbackState? state)
   {
       state = null;

       try
       {
           object? handleTarget = ((GCHandle)userData).Target;
           state = handleTarget as CallbackState;
           return state is not null;
       }
       catch
       {
           return false;
       }
   }
}

/// <summary>
/// Connection pool for managing multiple Perforce connections efficiently.
/// Supports concurrent operations across different P4 servers/users/workspaces.
/// </summary>
public class PerforceConnectionPool : IDisposable
{
    private readonly IntPtr _poolHandle;
    private readonly ILogger _logger;
    private readonly PerforceNativeLoggingOptions _nativeLoggingOptions;
    private bool _disposed = false;

    /// <summary>
    /// Tracks active native requests for cancellation support.
    /// Key: CommandId (Guid), Value: Native request ID (ulong)
    /// </summary>
    private readonly ConcurrentDictionary<Guid, ulong> _activeNativeRequests = new();

    public PerforceConnectionPool(ILogger logger, PerforceNativeLoggingOptions nativeLoggingOptions)
    {
        _logger = logger;
        _nativeLoggingOptions = nativeLoggingOptions;
        _poolHandle = PerforceConnection.Native.p4_pool_create();
        if (_poolHandle == IntPtr.Zero)
            throw new InvalidOperationException("Failed to create connection pool");
    }

    /// <summary>
    /// Attempts to cancel a native command by its command ID.
    /// </summary>
    /// <param name="commandId">The command ID to cancel.</param>
    /// <returns>True if cancellation was requested; false if command not found.</returns>
    public bool CancelNativeCommand(Guid commandId)
    {
        if (!_activeNativeRequests.TryGetValue(commandId, out ulong nativeRequestId))
            return false;

        int rc = PerforceConnection.Native.p4_pool_cancel(_poolHandle, nativeRequestId);
        return rc == 0;
    }

    /// <summary>
    /// Drops cached tagged and raw native clients for a connection so the next command reinitializes auth state.
    /// </summary>
    public int DropConnection(string port, string user, string client)
    {
        ThrowIfDisposed();

        int dropped = PerforceConnection.Native.p4_pool_drop_connection(_poolHandle, port, user, client);
        if (dropped < 0)
        {
            _logger.Warning(
                "Native Perforce pool failed to drop cached connection for {User}@{Port} ({Client})",
                user,
                port,
                client);
            return 0;
        }

        if (dropped > 0)
        {
            _logger.Information(
                "Dropped {Count} cached native Perforce connection(s) for {User}@{Port} ({Client})",
                dropped,
                user,
                port,
                client);
        }

        return dropped;
    }

    public void Dispose()
    {
        if (!_disposed && _poolHandle != IntPtr.Zero)
        {
            PerforceConnection.Native.p4_pool_destroy(_poolHandle);
            _disposed = true;
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(PerforceConnectionPool));
        }
    }

    private static ulong ToNativeRequestId(Guid commandId) =>
        commandId == Guid.Empty ? 0 : BitConverter.ToUInt64(commandId.ToByteArray(), 0);

    private PerforceCommandResult InvokePooledCommand(
        string nativeEntryPointName,
        Guid commandId,
        string port,
        string user,
        string client,
        string cmd,
        string[] args,
        Action<PerforceProgressUpdate>? progressHandler,
        Action<JsonElement>? outputHandler,
        bool collectOutput,
        Func<NativeArgumentArray, NativeCallbackRegistration, ulong, int> invokeNative,
        Func<Exception, bool>? ignoreCapturedException = null,
        Func<Exception, IReadOnlyList<string>, PerforceCommandResult>? mapCapturedException = null,
        bool supportsCancellation = true)
    {
        ThrowIfDisposed();

        var nativeCommandLogger = new PerforceNativeCommandLogger(
            _logger,
            _nativeLoggingOptions,
            commandId,
            nativeEntryPointName,
            PerforceNativeCommandLogger.BuildCommandText(cmd, args),
            PerforceNativeCommandLogger.BuildConnectionKey(port, user, client));
        using var nativeArgs = new NativeArgumentArray(args);
        using var callback = new NativeCallbackRegistration(progressHandler, outputHandler, collectOutput, nativeCommandLogger);
        using var requestRegistration = new NativeRequestRegistration(_activeNativeRequests, commandId);

        nativeCommandLogger.LogStart();
        int rc = invokeNative(nativeArgs, callback, requestRegistration.NativeRequestId);
        nativeCommandLogger.LogInvokeReturned(rc);
        if (supportsCancellation && rc == -2)
        {
            throw new OperationCanceledException("Command was cancelled by user");
        }

        if (rc != 0)
        {
            throw new InvalidOperationException($"{nativeEntryPointName} returned {rc}");
        }

        if (callback.CapturedException is Exception captured)
        {
            if (mapCapturedException is not null)
            {
                return mapCapturedException(captured, callback.Warnings);
            }

            if (captured is PerforceException perforceException &&
                PerforceAuthenticationErrorClassifier.IsAuthenticationError(perforceException.Message))
            {
                return CreateAuthenticationFailureResult(perforceException.Message, callback.Warnings);
            }

            if (ignoreCapturedException?.Invoke(captured) != true)
            {
                ExceptionDispatchInfo.Capture(captured).Throw();
            }
        }

        return new PerforceCommandResult
        {
            Records = callback.Results,
            WarningMessages = callback.Warnings
        };
    }

    private static PerforceCommandResult CreateAuthenticationFailureResult(
        string message,
        IReadOnlyList<string> warnings)
    {
        return new PerforceCommandResult
        {
            Success = false,
            ErrorOutput = message,
            WarningMessages = warnings
        };
    }

    private sealed class NativeArgumentArray : IDisposable
    {
        public IntPtr[] Values { get; }
        public int Length => Values.Length;

        public NativeArgumentArray(string[] args)
        {
            Values = new IntPtr[args.Length];
            for (int i = 0; i < args.Length; ++i)
            {
                Values[i] = Marshal.StringToHGlobalAnsi(args[i]);
            }
        }

        public void Dispose()
        {
            foreach (IntPtr value in Values)
            {
                if (value != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(value);
                }
            }
        }
    }

    private sealed class NativeCallbackRegistration : IDisposable
    {
        private readonly GCHandle _handle;
        private Exception? _capturedException;
        private PerforceConnection.Native.P4InputCb? _inputCallback;

        public List<JsonElement> Results { get; } = [];
        public List<string> Warnings { get; } = [];
        public Exception? CapturedException => _capturedException;
        public IntPtr UserData => (IntPtr)_handle;

        private readonly PerforceNativeCommandLogger? _nativeLogger;

        public NativeCallbackRegistration(
            Action<PerforceProgressUpdate>? progressHandler = null,
            Action<JsonElement>? outputHandler = null,
            bool collectOutput = true,
            PerforceNativeCommandLogger? nativeLogger = null)
        {
            _nativeLogger = nativeLogger;
            var state = new PerforceConnection.CallbackState(
                Results,
                Warnings,
                ex => _capturedException = ex,
                progressHandler,
                outputHandler,
                collectOutput,
                nativeLogger);
            _handle = GCHandle.Alloc(state);
        }

        public PerforceConnection.Native.P4InputCb CreateInputCallback(Func<string> inputProvider)
        {
            _inputCallback = (buffer, maxLen, _) =>
            {
                try
                {
                    _nativeLogger?.LogInputRequested();
                    string input = inputProvider();
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(input);
                    if (bytes.Length >= maxLen)
                    {
                        throw new InvalidOperationException(
                            $"Native Perforce input is too large for the allocated input buffer. Input bytes={bytes.Length}, buffer bytes={maxLen}.");
                    }

                    int copyLen = Math.Min(bytes.Length, maxLen - 1);
                    Marshal.Copy(bytes, 0, buffer, copyLen);
                    Marshal.WriteByte(buffer, copyLen, 0);
                }
                catch (Exception ex)
                {
                    _capturedException = ex;
                    Marshal.WriteByte(buffer, 0, 0);
                }
            };

            return _inputCallback;
        }

        public void Dispose()
        {
            _nativeLogger?.LogCompletion(Results.Count, Warnings.Count, _capturedException);
            if (_handle.IsAllocated)
            {
                _handle.Free();
            }
        }
    }

    private sealed class NativeRequestRegistration : IDisposable
    {
        private readonly ConcurrentDictionary<Guid, ulong> _activeRequests;
        private readonly Guid _commandId;

        public ulong NativeRequestId { get; }

        public NativeRequestRegistration(ConcurrentDictionary<Guid, ulong> activeRequests, Guid commandId)
        {
            _activeRequests = activeRequests;
            _commandId = commandId;
            NativeRequestId = ToNativeRequestId(commandId);

            if (commandId != Guid.Empty)
            {
                _activeRequests[commandId] = NativeRequestId;
            }
        }

        public void Dispose()
        {
            if (_commandId != Guid.Empty)
            {
                _activeRequests.TryRemove(_commandId, out _);
            }
        }
    }

    /// <summary>
    /// Gets the current ticket from the user's ticket file without invoking login prompts.
    /// </summary>
    /// <param name="port">Perforce server port</param>
    /// <param name="user">Perforce user</param>
    /// <param name="ticketFilePath">Optional explicit ticket file path</param>
    /// <returns>Ticket string when available; otherwise null</returns>
    public string? GetExistingTicket(string port, string user, string? ticketFilePath = null)
    {
        _ = TryGetExistingTicket(port, user, out string? ticket, out _, ticketFilePath);
        return ticket;
    }

    /// <summary>
    /// Attempts to get the current ticket from the user's ticket file without invoking login prompts.
    /// </summary>
    /// <param name="port">Perforce server port</param>
    /// <param name="user">Perforce user</param>
    /// <param name="ticket">Resolved ticket value when available</param>
    /// <param name="diagnostic">Diagnostic message when lookup fails</param>
    /// <param name="ticketFilePath">Optional explicit ticket file path</param>
    /// <returns>True when a non-empty ticket was found; otherwise false</returns>
    public bool TryGetExistingTicket(
        string port,
        string user,
        out string? ticket,
        out string? diagnostic,
        string? ticketFilePath = null)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(PerforceConnectionPool));

        ticket = null;
        diagnostic = null;

        IntPtr ticketPtr = IntPtr.Zero;
        IntPtr errPtr = IntPtr.Zero;
        try
        {
            int rc = PerforceConnection.Native.p4_get_ticket(
                port,
                user,
                ticketFilePath,
                out ticketPtr,
                out errPtr);

            string? nativeError = errPtr != IntPtr.Zero
                ? Marshal.PtrToStringUTF8(errPtr)
                : null;

            if (rc != 0)
            {
                diagnostic = string.IsNullOrWhiteSpace(nativeError)
                    ? $"p4_get_ticket failed with rc={rc}"
                    : $"p4_get_ticket failed with rc={rc}: {nativeError}";
                return false;
            }

            if (ticketPtr == IntPtr.Zero)
            {
                diagnostic = "p4_get_ticket succeeded but returned no ticket";
                return false;
            }

            ticket = Marshal.PtrToStringUTF8(ticketPtr);
            if (string.IsNullOrWhiteSpace(ticket))
            {
                diagnostic = "p4_get_ticket returned an empty ticket";
                ticket = null;
                return false;
            }

            ticket = ticket.Trim();
            return true;
        }
        catch (EntryPointNotFoundException ex)
        {
            // Older native binaries may not expose p4_get_ticket yet.
            diagnostic = $"Native entrypoint p4_get_ticket not found: {ex.Message}";
            return false;
        }
        catch (DllNotFoundException ex)
        {
            diagnostic = $"Native perforce library not found: {ex.Message}";
            return false;
        }
        catch (BadImageFormatException ex)
        {
            diagnostic = $"Native perforce library could not be loaded: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            diagnostic = $"Unexpected error retrieving ticket: {ex.Message}";
            return false;
        }
        finally
        {
            if (ticketPtr != IntPtr.Zero)
            {
                PerforceConnection.Native.p4_free_string(ticketPtr);
            }

            if (errPtr != IntPtr.Zero)
            {
                PerforceConnection.Native.p4_free_string(errPtr);
            }
        }
    }

    /// <summary>
    /// Execute a Perforce command using the connection pool.
    /// Connections are automatically created and reused based on (port, user, client) combination.
    /// </summary>
    /// <param name="port">Perforce server port (e.g., "ssl:perforce.company.com:1666")</param>
    /// <param name="user">Perforce username</param>
    /// <param name="client">Perforce workspace/client name</param>
    /// <param name="password">Optional password for authentication</param>
    /// <param name="cmd">Perforce command to execute</param>
    /// <param name="args">Command arguments</param>
    /// <returns>List of JSON elements representing command results</returns>
    public IReadOnlyList<JsonElement> Run(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        params string[] args) =>
        RunDetailed(port, user, client, password, cmd, Guid.Empty, args).Records;

    /// <summary>
    /// Execute a Perforce command using the connection pool with cancellation support.
    /// </summary>
    /// <param name="port">Perforce server port</param>
    /// <param name="user">Perforce username</param>
    /// <param name="client">Perforce workspace/client name</param>
    /// <param name="password">Optional password for authentication</param>
    /// <param name="cmd">Perforce command to execute</param>
    /// <param name="commandId">Command ID for cancellation tracking</param>
    /// <param name="args">Command arguments</param>
    /// <returns>List of JSON elements representing command results</returns>
    public IReadOnlyList<JsonElement> Run(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args)
        => RunDetailed(port, user, client, password, cmd, commandId, args).Records;

    public PerforceCommandResult RunDetailed(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args)
    {
        return InvokePooledCommand(
            nativeEntryPointName: nameof(PerforceConnection.Native.p4_pool_run_async_ex),
            commandId: commandId,
            port: port,
            user: user,
            client: client,
            cmd: cmd,
            args: args,
            progressHandler: null,
            outputHandler: null,
            collectOutput: true,
            invokeNative: (nativeArgs, callback, nativeRequestId) => PerforceConnection.Native.p4_pool_run_async_ex(
                _poolHandle,
                port,
                user,
                client,
                password,
                cmd,
                nativeArgs.Length,
                nativeArgs.Values,
                PerforceConnection.Callback,
                callback.UserData,
                nativeRequestId),
            ignoreCapturedException: ex => ex.Message.Contains("Slashes (/) not allowed", StringComparison.Ordinal),
            supportsCancellation: true);
    }

    /// <summary>
    /// Execute a Perforce command using the connection pool with native progress callbacks.
    /// </summary>
    public IReadOnlyList<JsonElement> RunWithProgress(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        Action<PerforceProgressUpdate>? progressHandler,
        params string[] args)
        => RunWithProgressDetailed(
            port,
            user,
            client,
            password,
            cmd,
            commandId,
            progressHandler,
            outputHandler: null,
            collectOutput: true,
            args: args).Records;

    public PerforceCommandResult RunWithProgressDetailed(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        Action<PerforceProgressUpdate>? progressHandler,
        Action<JsonElement>? outputHandler = null,
        bool collectOutput = true,
        params string[] args)
    {
        return InvokePooledCommand(
            nativeEntryPointName: nameof(PerforceConnection.Native.p4_pool_run_async_with_progress_ex),
            commandId: commandId,
            port: port,
            user: user,
            client: client,
            cmd: cmd,
            args: args,
            progressHandler: progressHandler,
            outputHandler: outputHandler,
            collectOutput: collectOutput,
            invokeNative: (nativeArgs, callback, nativeRequestId) => PerforceConnection.Native.p4_pool_run_async_with_progress_ex(
                _poolHandle,
                port,
                user,
                client,
                password,
                cmd,
                nativeArgs.Length,
                nativeArgs.Values,
                PerforceConnection.Callback,
                PerforceConnection.ProgressCallback,
                callback.UserData,
                nativeRequestId),
            supportsCancellation: true);
    }

    /// <summary>
    /// Execute a Perforce command asynchronously using the connection pool.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        params string[] args) =>
        Task.Run(() => Run(port, user, client, password, cmd, args));

    /// <summary>
    /// Execute a Perforce command asynchronously with cancellation support.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args) =>
        Task.Run(() => Run(port, user, client, password, cmd, commandId, args));

    public Task<PerforceCommandResult> RunDetailedAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args) =>
        Task.Run(() => RunDetailed(port, user, client, password, cmd, commandId, args));

    /// <summary>
    /// Execute a Perforce command asynchronously with native progress callbacks.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunWithProgressAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        Action<PerforceProgressUpdate>? progressHandler,
        params string[] args) =>
        Task.Run(() => RunWithProgress(port, user, client, password, cmd, commandId, progressHandler, args));

    public Task<PerforceCommandResult> RunWithProgressDetailedAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        Action<PerforceProgressUpdate>? progressHandler,
        Action<JsonElement>? outputHandler = null,
        bool collectOutput = true,
        params string[] args) =>
        Task.Run(() => RunWithProgressDetailed(
            port,
            user,
            client,
            password,
            cmd,
            commandId,
            progressHandler,
            outputHandler,
            collectOutput,
            args));

    /// <summary>
    /// Convenience method for commands that don't require authentication.
    /// </summary>
    public IReadOnlyList<JsonElement> Run(
        string port,
        string user,
        string client,
        string cmd,
        params string[] args) =>
        Run(port, user, client, null, cmd, args);

    /// <summary>
    /// Convenience async method for commands that don't require authentication.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunAsync(
        string port,
        string user,
        string client,
        string cmd,
        params string[] args) =>
        RunAsync(port, user, client, null, cmd, args);

    /// <summary>
    /// Execute a Perforce command using the connection pool with raw text output.
    /// Use this for commands like diff2 that need untagged output.
    /// </summary>
    /// <param name="port">Perforce server port (e.g., "ssl:perforce.company.com:1666")</param>
    /// <param name="user">Perforce username</param>
    /// <param name="client">Perforce workspace/client name</param>
    /// <param name="password">Optional password for authentication</param>
    /// <param name="cmd">Perforce command to execute</param>
    /// <param name="args">Command arguments</param>
    /// <returns>List of JSON elements with raw text data</returns>
    public IReadOnlyList<JsonElement> RunRaw(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        params string[] args) =>
        RunRawDetailed(port, user, client, password, cmd, Guid.Empty, args).Records;

    /// <summary>
    /// Execute a Perforce command using the connection pool with raw text output and cancellation support.
    /// </summary>
    public IReadOnlyList<JsonElement> RunRaw(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args)
        => RunRawDetailed(port, user, client, password, cmd, commandId, args).Records;

    public PerforceCommandResult RunRawDetailed(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args)
    {
        return InvokePooledCommand(
            nativeEntryPointName: nameof(PerforceConnection.Native.p4_pool_run_raw_async_ex),
            commandId: commandId,
            port: port,
            user: user,
            client: client,
            cmd: cmd,
            args: args,
            progressHandler: null,
            outputHandler: null,
            collectOutput: true,
            invokeNative: (nativeArgs, callback, nativeRequestId) => PerforceConnection.Native.p4_pool_run_raw_async_ex(
                _poolHandle,
                port,
                user,
                client,
                password,
                cmd,
                nativeArgs.Length,
                nativeArgs.Values,
                PerforceConnection.Callback,
                callback.UserData,
                nativeRequestId),
            supportsCancellation: true);
    }

    /// <summary>
    /// Execute a Perforce command asynchronously using the connection pool with raw text output.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunRawAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        params string[] args) =>
        Task.Run(() => RunRaw(port, user, client, password, cmd, args));

    /// <summary>
    /// Execute a Perforce command asynchronously with raw text output and cancellation support.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunRawAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args) =>
        Task.Run(() => RunRaw(port, user, client, password, cmd, commandId, args));

    public Task<PerforceCommandResult> RunRawDetailedAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        Guid commandId,
        params string[] args) =>
        Task.Run(() => RunRawDetailed(port, user, client, password, cmd, commandId, args));

    /// <summary>
    /// Convenience method for raw commands that don't require authentication.
    /// </summary>
    public IReadOnlyList<JsonElement> RunRaw(
        string port,
        string user,
        string client,
        string cmd,
        params string[] args) =>
        RunRaw(port, user, client, null, cmd, args);

    /// <summary>
    /// Convenience async method for raw commands that don't require authentication.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunRawAsync(
        string port,
        string user,
        string client,
        string cmd,
        params string[] args) =>
        RunRawAsync(port, user, client, null, cmd, args);

    /// <summary>
    /// Execute a Perforce command that requires input data (e.g., p4 login).
    /// The inputProvider function will be called when the command requests input.
    /// </summary>
    /// <param name="port">Perforce server port</param>
    /// <param name="user">Perforce username</param>
    /// <param name="client">Perforce workspace/client name</param>
    /// <param name="password">Optional password (typically null for login)</param>
    /// <param name="cmd">Perforce command to execute</param>
    /// <param name="args">Command arguments</param>
    /// <param name="inputProvider">Function to provide input data when requested</param>
    /// <returns>List of JSON elements representing command results</returns>
    public IReadOnlyList<JsonElement> RunWithInput(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        string[] args,
        Func<string> inputProvider)
        => RunWithInputDetailed(port, user, client, password, cmd, args, inputProvider).Records;

    public PerforceCommandResult RunWithInputDetailed(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        string[] args,
        Func<string> inputProvider)
    {
        return InvokePooledCommand(
            nativeEntryPointName: nameof(PerforceConnection.Native.p4_pool_run_with_input_async),
            commandId: Guid.Empty,
            port: port,
            user: user,
            client: client,
            cmd: cmd,
            args: args,
            progressHandler: null,
            outputHandler: null,
            collectOutput: true,
            invokeNative: (nativeArgs, callback, _) =>
            {
                var inputCallback = callback.CreateInputCallback(inputProvider);
                return PerforceConnection.Native.p4_pool_run_with_input_async(
                    _poolHandle,
                    port,
                    user,
                    client,
                    password,
                    cmd,
                    nativeArgs.Length,
                    nativeArgs.Values,
                    PerforceConnection.Callback,
                    inputCallback,
                    callback.UserData);
            },
            mapCapturedException: (captured, warnings) =>
            {
                string errorJson = JsonSerializer.Serialize(new { message = captured.Message });
                return new PerforceCommandResult
                {
                    Success = false,
                    Records = [JsonSerializer.Deserialize<JsonElement>(errorJson)],
                    WarningMessages = warnings,
                    ErrorOutput = captured.Message
                };
            },
            supportsCancellation: false);
    }

    /// <summary>
    /// Execute a Perforce command asynchronously that requires input data.
    /// </summary>
    public Task<IReadOnlyList<JsonElement>> RunWithInputAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        string[] args,
        Func<string> inputProvider) =>
        Task.Run(() => RunWithInput(port, user, client, password, cmd, args, inputProvider));

    public Task<PerforceCommandResult> RunWithInputDetailedAsync(
        string port,
        string user,
        string client,
        string? password,
        string cmd,
        string[] args,
        Func<string> inputProvider) =>
        Task.Run(() => RunWithInputDetailed(port, user, client, password, cmd, args, inputProvider));
}
