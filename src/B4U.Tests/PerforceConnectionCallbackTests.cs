using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using B4U.Perforce.Native;
using Xunit;

namespace B4U.Tests;

public sealed class PerforceConnectionCallbackTests
{
    [Fact]
    public void WarningEnvelope_IsCapturedAsWarning_AndNotAddedToResults()
    {
        var results = new List<JsonElement>();
        var warnings = new List<string>();
        Exception? captured = null;
        var state = new PerforceConnection.CallbackState(results, warnings, ex => captured = ex);
        GCHandle handle = GCHandle.Alloc(state);
        IntPtr json = Marshal.StringToCoTaskMemUTF8("""{"code":"error","severity":"2","generic":"0","data":"Translation of file content failed near line 1 file C:\\temp\\broken.rc"}""");

        try
        {
            PerforceConnection.Callback(json, (IntPtr)handle);
        }
        finally
        {
            Marshal.FreeCoTaskMem(json);
            if (handle.IsAllocated)
            {
                handle.Free();
            }
        }

        Assert.Null(captured);
        Assert.Empty(results);
        Assert.Single(warnings);
        Assert.Contains("Translation of file content failed", warnings[0], StringComparison.Ordinal);
    }
}
