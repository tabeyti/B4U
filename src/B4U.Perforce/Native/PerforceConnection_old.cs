//using System;
//using System.Collections.Generic;
//using System.Runtime.InteropServices;
//using System.Text.Json;
//using System.Threading.Tasks;

//namespace B4U.Perforce.Native;

///// <summary>Exception raised for any Perforce-side error or prompt.</summary>
//public sealed class PerforceException : Exception
//{
//    public int Severity { get; }
//    public int Generic { get; }

//    public PerforceException(string msg, int severity = 0, int generic = 0)
//        : base(msg) { Severity = severity; Generic = generic; }
//}

//public sealed class PerforceConnection : IDisposable
//{
//    /* =======  native glue  ======================================= */

//    private static class Native
//    {
//        private const string Dll = "Native/perforce_native";

//        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
//        public static extern IntPtr p4_open(
//            string? port, string? user, string? client, string? passwd,
//            out IntPtr errOut);

//        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
//        public delegate void P4OutputCb(IntPtr jsonUtf8, IntPtr userData);

//        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
//        public static extern int p4_run(
//            IntPtr handle,
//            string cmd,
//            int argc,
//            IntPtr[] argv,
//            P4OutputCb cb,
//            IntPtr userData);

//        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
//        public static extern void p4_close(IntPtr handle);
//    }

//    /* =======  state  ============================================= */

//    private readonly IntPtr _h;
//    private readonly object _runLock = new();        // p4api handle is not thread-safe

//    /* ----- ctor / dtor ------------------------------------------- */

//    public PerforceConnection(
//        string port,
//        string user,
//        string client,
//        string? password = null)
//    {
//        IntPtr err;
//        _h = Native.p4_open(port, user, client, password, out err);
//        if (_h == IntPtr.Zero)
//            throw new InvalidOperationException(
//                Marshal.PtrToStringUTF8(err) ?? "<p4_open failed>");
//    }

//    public void Dispose()
//    {
//        if (_h != IntPtr.Zero) Native.p4_close(_h);
//    }

//    /* =======  synchronous API  =================================== */

//    public IReadOnlyList<JsonElement> Run(string cmd, params string[] args)
//    {
//        lock (_runLock)
//        {
//            var results = new List<JsonElement>();
//            Exception? captured = null;

//            // marshal argv
//            IntPtr[] native = new IntPtr[args.Length];
//            for (int i = 0; i < args.Length; ++i)
//                native[i] = Marshal.StringToHGlobalAnsi(args[i]);

//            var state = new CallbackState(results, ex => captured = ex);
//            var gch = GCHandle.Alloc(state);

//            try
//            {
//                int rc = Native.p4_run(
//                    _h,
//                    cmd,
//                    native.Length,
//                    native,
//                    Callback,
//                    (IntPtr)gch);

//                if (rc != 0)
//                    throw new InvalidOperationException($"p4_run returned {rc}");

//                if (captured is not null) throw captured;

//                return results;
//            }
//            finally
//            {
//                foreach (IntPtr p in native) Marshal.FreeHGlobal(p);
//                if (gch.IsAllocated) gch.Free();
//            }
//        }
//    }

//    /* =======  async helper  ====================================== */

//    public Task<IReadOnlyList<JsonElement>> RunAsync(string cmd, params string[] args) =>
//        Task.Run(() => Run(cmd, args));

//    /* =======  callback plumbing  ================================= */

//    private sealed class CallbackState
//    {
//        public readonly List<JsonElement> Sink;
//        private readonly Action<Exception> _signalError;

//        public CallbackState(List<JsonElement> sink, Action<Exception> signalError)
//        {
//            Sink = sink;
//            _signalError = signalError;
//        }

//        public void Error(Exception ex) => _signalError(ex);
//    }

//    private static void Callback(IntPtr jsonUtf8, IntPtr userData)
//    {
//        string json = Marshal.PtrToStringUTF8(jsonUtf8)!;

//        var state = (CallbackState)((GCHandle)userData).Target!;

//        using var doc = JsonDocument.Parse(json);
//        var root = doc.RootElement;
//        string code = root.GetProperty("code").GetString() ?? "";

//        switch (code)
//        {
//            case "stat":
//            case "info":
//            case "text":
//                state.Sink.Add(
//                    root.GetProperty("data").Clone());     // common envelope: return payload only
//                break;

//            case "prompt":
//                state.Error(new PerforceException(
//                    root.GetProperty("data").GetString() ?? "Server requested input"));
//                break;

//            case "error":
//                if (json.Contains("no such file(s)")) break;
//                state.Error(new PerforceException(
//                    root.GetProperty("data").GetString() ?? "Perforce error",
//                    severity: root.TryGetProperty("severity", out var sev) ? ParseInt(sev) : 0,
//                    generic: root.TryGetProperty("generic", out var gen) ? ParseInt(gen) : 0));
//                break;

//            default:
//                state.Error(new InvalidOperationException($"Unknown record code '{code}'"));
//                break;
//        }
//    }

//    static int ParseInt(JsonElement e)
//    {
//        return e.ValueKind switch
//        {
//            JsonValueKind.Number => e.GetInt32(),
//            JsonValueKind.String when int.TryParse(e.GetString(), out var n) => n,
//            _ => 0
//        };
//    }
//}
