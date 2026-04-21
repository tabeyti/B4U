# Native Layer Testing Plan

This document defines a comprehensive testing strategy for validating the C#-to-native Perforce bridge layer. The goal is to ensure correctness, performance, and reliability of the native interop without involving UI components.

## Overview

### Architecture Summary

The B4Unative layer consists of:

| Component | Location | Purpose |
| --- | --- | --- |
| `perforce_native.dll` | `native/` | Native bridge exposing P4API to managed code |
| `PerforceConnection.cs` | `B4U.Perforce/Native/` | P/Invoke declarations and managed wrappers |
| `PerforceConnectionPool` | `B4U.Perforce/Native/` | Connection pooling with concurrent request support |
| `PerforceService.cs` | `B4U.Perforce/` | High-level service consuming the native pool |

### Data Flow

```
C# PerforceService
    ↓ RunAsync / RunRawAsync / RunWithInputAsync
PerforceConnectionPool
    ↓ Task.Run(() => Run(...))
Native P/Invoke (p4_pool_run_async_ex, etc.)
    ↓ Enqueue request
Native Worker Thread Pool (2-4 threads)
    ↓ Checkout connection from per-key pool
Native ClientApi.Run(...)
    ↓ JSON callbacks (OutputStat, OutputInfo, HandleError, etc.)
JsonUser → P4OutputCb callback
    ↓ Marshal.PtrToStringUTF8
C# CallbackState → List<JsonElement>
    ↓ Return to caller
PerforceService extension methods parse into typed records
```

### Key Native Exports

| Export | Purpose |
| --- | --- |
| `p4_pool_create` | Create connection pool |
| `p4_pool_run_async_ex` | Execute tagged command with cancellation support |
| `p4_pool_run_raw_async_ex` | Execute untagged command (diff, print) |
| `p4_pool_run_with_input_async_ex` | Execute command requiring input (login) |
| `p4_pool_run_async_with_progress_ex` | Execute with progress callbacks (sync) |
| `p4_pool_cancel` | Cancel in-flight request |
| `p4_pool_destroy` | Destroy pool and cleanup |
| `p4_get_ticket` | Read existing ticket from ticket file |

---

## Test Categories

### 1. Connection Pool Lifecycle Tests

**Goal**: Verify pool creation, destruction, and resource cleanup.

| Test | Description | Expected |
| --- | --- | --- |
| `Pool_Create_ReturnsValidHandle` | Create pool via `p4_pool_create` | Non-null handle |
| `Pool_Destroy_ReleasesResources` | Destroy pool, verify no leaks | Clean shutdown |
| `Pool_MultipleCreate_IndependentPools` | Create multiple pools | Each operates independently |
| `Pool_DestroyDuringRequest_GracefulShutdown` | Destroy while requests pending | Requests complete or cancel cleanly |

### 2. Basic Command Execution Tests

**Goal**: Verify correct response parsing for common P4 commands.

| Test | Description | Command | Expected |
| --- | --- | --- | --- |
| `Run_Info_ReturnsValidRecord` | Execute `p4 info` | `info` | Single record with serverVersion, userName, etc. |
| `Run_Users_ReturnsUserList` | Execute `p4 users` | `users` | List of user records |
| `Run_Dirs_ReturnsDirectories` | Execute `p4 dirs //depot/*` | `dirs` | List of depot directories |
| `Run_Fstat_ReturnsFStatRecord` | Execute `p4 fstat` on known file | `fstat` | FStatRecord with depotFile, clientFile, etc. |
| `Run_Changes_ReturnsChangeRecords` | Execute `p4 changes -m 10` | `changes` | List of change records |
| `Run_Describe_ReturnsChangeDetails` | Execute `p4 describe -s <CL>` | `describe` | Change description with affected files |

### 3. Raw Output Tests

**Goal**: Verify untagged command output handling.

| Test | Description | Command | Expected |
| --- | --- | --- | --- |
| `RunRaw_Diff2_ReturnsUnifiedDiff` | Execute `p4 diff2` | `diff2` | Unified diff text |
| `RunRaw_Print_ReturnsFileContent` | Execute `p4 print` | `print` | File content as text |
| `RunRaw_Diff_ReturnsLocalDiff` | Execute `p4 diff` on opened file | `diff` | Local changes diff |

### 4. Error Handling Tests

**Goal**: Verify error propagation from native to managed layer.

| Test | Description | Expected |
| --- | --- | --- |
| `Run_InvalidCommand_ThrowsPerforceException` | Execute nonexistent command | PerforceException with error message |
| `Run_InvalidPath_ReturnsEmptyOrError` | Execute fstat on nonexistent path | Empty result or "no such file" |
| `Run_AuthRequired_ThrowsPerforceException` | Execute without valid auth | PerforceException with auth error |
| `Run_ServerUnreachable_ThrowsException` | Execute against invalid port | Exception with connection error |
| `Run_InvalidClient_ThrowsException` | Execute with invalid client spec | PerforceException |

### 5. Concurrency Tests

**Goal**: Verify concurrent request handling per the pool design.

| Test | Description | Expected |
| --- | --- | --- |
| `Concurrent_DifferentKeys_Overlap` | Fire requests to different (port,user,client) | Requests overlap in time |
| `Concurrent_SameKey_OverlapWithinLimit` | Fire 4+ requests to same key | Up to 4 overlap, others queue |
| `Concurrent_MixedTaggedRaw_Isolated` | Fire tagged and raw to same key | Use separate connection keys |
| `Concurrent_GlobalLimit_Respected` | Fire 10+ requests across keys | Max 8 concurrent handles |
| `Concurrent_NoDeadlock_UnderLoad` | Fire 50+ requests rapidly | All complete without deadlock |

### 6. Cancellation Tests

**Goal**: Verify request cancellation via `p4_pool_cancel`.

| Test | Description | Expected |
| --- | --- | --- |
| `Cancel_QueuedRequest_ReturnsMinusTwo` | Cancel before execution starts | Returns -2, callback receives cancel error |
| `Cancel_InFlightRequest_Aborts` | Cancel during execution | Request aborts, handle discarded |
| `Cancel_CompletedRequest_NoOp` | Cancel after completion | Returns -1 (not found) |
| `Cancel_MultipleRequests_AllCancelled` | Cancel batch of requests | All cancelled requests return -2 |

### 7. Progress Callback Tests

**Goal**: Verify progress reporting for long-running commands.

| Test | Description | Expected |
| --- | --- | --- |
| `Progress_Sync_ReportsProgress` | Execute `p4 sync` with progress | Progress callbacks received |
| `Progress_LargeFile_ReportsFileSize` | Sync large file | FileSize populated in progress |
| `Progress_Done_CalledOnCompletion` | Complete sync operation | Done=true callback received |
| `Progress_Cancel_StopsCallbacks` | Cancel during sync | No more callbacks after cancel |

### 8. Input Callback Tests

**Goal**: Verify input-driven commands (login).

| Test | Description | Expected |
| --- | --- | --- |
| `Input_Login_AcceptsPassword` | Execute `p4 login` with input callback | Login succeeds, ticket created |
| `Input_EmptyPassword_Fails` | Provide empty password | Login fails with auth error |
| `Input_CallbackThrows_GracefulFailure` | Input callback throws exception | Command fails gracefully |

### 9. Ticket Handling Tests

**Goal**: Verify ticket file reading via `p4_get_ticket`.

| Test | Description | Expected |
| --- | --- | --- |
| `GetTicket_ValidTicket_ReturnsTicket` | Read existing ticket | Non-empty ticket string |
| `GetTicket_NoTicket_ReturnsNull` | Read when no ticket exists | Null with diagnostic |
| `GetTicket_InvalidPort_ReturnsNull` | Read with wrong port | Null with diagnostic |
| `GetTicket_CustomPath_ReadsFromPath` | Read from custom ticket file | Ticket from specified file |

### 10. JSON Parsing Tests

**Goal**: Verify JSON envelope handling in callbacks.

| Test | Description | Expected |
| --- | --- | --- |
| `Callback_StatCode_ExtractsData` | Receive `{"code":"stat","data":{...}}` | Data extracted to JsonElement |
| `Callback_InfoCode_ExtractsData` | Receive `{"code":"info","data":"..."}` | Data extracted |
| `Callback_TextCode_ExtractsData` | Receive `{"code":"text","data":"..."}` | Data extracted |
| `Callback_ErrorSeverity3Plus_Throws` | Receive error with severity â‰¥ 3 | PerforceException thrown |
| `Callback_ErrorSeverity1or2_TreatsAsInfo` | Receive warning (severity 1-2) | Treated as normal output |
| `Callback_PromptCode_ThrowsOrCallsInput` | Receive prompt | Throws or invokes input callback |
| `Callback_UnknownCode_Throws` | Receive unknown code | InvalidOperationException |

### 11. Memory and Resource Tests

**Goal**: Verify no memory leaks or handle leaks.

| Test | Description | Expected |
| --- | --- | --- |
| `Memory_RepeatedRequests_NoLeak` | Execute 1000 requests, measure memory | Stable memory footprint |
| `Memory_LargeResponse_NoLeak` | Execute command returning large data | Memory released after parse |
| `Handle_ConnectionReuse_NoLeak` | Reuse connections repeatedly | Handle count stable |
| `Handle_CancelledRequests_Discarded` | Cancel many requests | Handles properly discarded |
| `GCHandle_ProperlyFreed` | Verify GCHandle cleanup | No orphaned handles |

### 12. Performance Benchmarks

**Goal**: Establish baseline performance metrics.

| Benchmark | Description | Metric |
| --- | --- | --- |
| `Perf_SingleRequest_Latency` | Single `p4 info` round-trip | Milliseconds |
| `Perf_BatchRequests_Throughput` | 100 sequential requests | Requests/second |
| `Perf_ConcurrentRequests_Throughput` | 100 concurrent requests | Requests/second |
| `Perf_LargeResponse_ParseTime` | Parse 10MB response | Milliseconds |
| `Perf_ConnectionReuse_Overhead` | Reused vs new connection | Delta milliseconds |

---

## Test Infrastructure

### Test Project Structure

```
B4U.Perforce.Tests/
â”œâ”€â”€ ConnectionPoolTests.cs       # Pool lifecycle
â”œâ”€â”€ CommandExecutionTests.cs     # Basic commands
â”œâ”€â”€ RawOutputTests.cs            # Untagged commands
â”œâ”€â”€ ErrorHandlingTests.cs        # Error propagation
â”œâ”€â”€ ConcurrencyTests.cs          # Parallel execution
â”œâ”€â”€ CancellationTests.cs         # Request cancellation
â”œâ”€â”€ ProgressCallbackTests.cs     # Progress reporting
â”œâ”€â”€ InputCallbackTests.cs        # Input-driven commands
â”œâ”€â”€ TicketHandlingTests.cs       # Ticket file operations
â”œâ”€â”€ JsonParsingTests.cs          # Callback parsing
â”œâ”€â”€ MemoryTests.cs               # Resource management
â”œâ”€â”€ Benchmarks/
â”‚   â””â”€â”€ PerformanceBenchmarks.cs # BenchmarkDotNet benchmarks
â”œâ”€â”€ Fixtures/
â”‚   â”œâ”€â”€ PerforceTestFixture.cs   # Shared P4 connection setup
â”‚   â””â”€â”€ TestServerFixture.cs     # Optional: local test server
â””â”€â”€ Helpers/
    â”œâ”€â”€ TestConnectionConfig.cs  # Connection configuration
    â””â”€â”€ AssertionHelpers.cs      # Custom assertions
```

### Test Configuration

Tests require a live Perforce server. Configuration via environment variables:

```bash
B4U_TEST_PORT=ssl:perforce.example.com:1666
B4U_TEST_USER=testuser
B4U_TEST_CLIENT=testclient
B4U_TEST_PASSWORD=testpassword  # Optional, for auth tests
B4U_TEST_DEPOT_PATH=//depot/test/...  # Known test path
```

### Test Fixture Example

```csharp
public class PerforceTestFixture : IDisposable
{
    public PerforceConnectionPool Pool { get; }
    public string Port { get; }
    public string User { get; }
    public string Client { get; }
    public string? Password { get; }
    
    public PerforceTestFixture()
    {
        Port = Environment.GetEnvironmentVariable("B4U_TEST_PORT") 
            ?? throw new SkipException("B4U_TEST_PORT not set");
        User = Environment.GetEnvironmentVariable("B4U_TEST_USER") 
            ?? throw new SkipException("B4U_TEST_USER not set");
        Client = Environment.GetEnvironmentVariable("B4U_TEST_CLIENT") 
            ?? throw new SkipException("B4U_TEST_CLIENT not set");
        Password = Environment.GetEnvironmentVariable("B4U_TEST_PASSWORD");
        
        Pool = new PerforceConnectionPool();
    }
    
    public void Dispose() => Pool.Dispose();
}
```

### Concurrency Test Helper

```csharp
public static class ConcurrencyTestHelpers
{
    public static async Task<(TimeSpan[] Durations, bool Overlapped)> MeasureOverlapAsync(
        Func<Task>[] tasks)
    {
        var starts = new DateTime[tasks.Length];
        var ends = new DateTime[tasks.Length];
        
        var wrappedTasks = tasks.Select((t, i) => Task.Run(async () =>
        {
            starts[i] = DateTime.UtcNow;
            await t();
            ends[i] = DateTime.UtcNow;
        })).ToArray();
        
        await Task.WhenAll(wrappedTasks);
        
        var durations = starts.Zip(ends, (s, e) => e - s).ToArray();
        
        // Check for overlap: any start < another's end
        bool overlapped = false;
        for (int i = 0; i < tasks.Length && !overlapped; i++)
        {
            for (int j = i + 1; j < tasks.Length; j++)
            {
                if (starts[i] < ends[j] && starts[j] < ends[i])
                {
                    overlapped = true;
                    break;
                }
            }
        }
        
        return (durations, overlapped);
    }
}
```

---

## Implementation Priority

### Phase 1: Foundation (Required)

1. **Test fixture and configuration** - Enable running tests against live server
2. **Basic command execution tests** - Verify core functionality works
3. **Error handling tests** - Ensure errors propagate correctly
4. **JSON parsing tests** - Verify callback handling

### Phase 2: Reliability (High Priority)

5. **Cancellation tests** - Critical for user experience
6. **Concurrency tests** - Validate pool design
7. **Memory tests** - Prevent resource leaks

### Phase 3: Features (Medium Priority)

8. **Progress callback tests** - Required for sync feature
9. **Input callback tests** - Required for authentication
10. **Ticket handling tests** - Required for session management
11. **Raw output tests** - Required for diff features

### Phase 4: Performance (Lower Priority)

12. **Performance benchmarks** - Establish baselines
13. **Stress tests** - Validate under load

---

## Success Criteria

The native layer testing is considered complete when:

1. **All Phase 1-3 tests pass** against a live Perforce server
2. **No memory leaks** detected in repeated execution
3. **Concurrency overlap confirmed** via timing measurements
4. **Cancellation works** for both queued and in-flight requests
5. **Error messages propagate** correctly to managed code
6. **Performance baselines established** and documented

---

## Related Documentation

- [Perforce Native Concurrency](../design/perforce-native-concurrency.md) - Pool architecture details
- [Adding a Perforce API Call](perforce-api.md) - Extension method patterns
- [Testing Guide](testing.md) - General testing practices
- [native/plan.md](../../../native/plan.md) - Native layer work log
- [native/README.md](../../../native/README.md) - Native build instructions

---

## Appendix: Native API Reference

### Callback Signatures

```cpp
// Output callback - receives JSON envelope
typedef void (*P4OutputCb)(const char* utf8Json, void* userData);

// Input callback - fills buffer with input data
typedef void (*P4InputCb)(char* buffer, int maxLen, void* userData);

// Progress callback - receives progress JSON
typedef void (*B4UrogressCb)(const char* utf8Json, void* userData);
```

### JSON Envelope Formats

```json
// Stat (tagged output)
{"code":"stat","data":{"depotFile":"//depot/file.txt","clientFile":"C:\\ws\\file.txt",...}}

// Info
{"code":"info","level":"0","data":"Server version info..."}

// Text (raw output)
{"code":"text","data":"line of text content"}

// Error
{"code":"error","severity":"3","generic":"17","data":"Error message"}

// Prompt
{"code":"prompt","message":"Enter password:","noEcho":"true"}

// Progress
{"code":"progress","data":{"type":1,"units":0,"total":100,"current":50,"done":false,...}}
```

### Return Codes

| Code | Meaning |
| --- | --- |
| 0 | Success |
| -1 | Invalid parameters or pool handle |
| -2 | Request cancelled |

### Pool Limits (Current)

| Limit | Value | Purpose |
| --- | --- | --- |
| MaxHandlesPerKey | 4 | Max concurrent handles per (port,user,client,mode) |
| MaxTotalHandles | 8 | Max concurrent handles across all keys |
| WorkerThreads | 2-4 | Hardware-aware worker count |
