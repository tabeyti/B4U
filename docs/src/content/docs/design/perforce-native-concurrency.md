# Perforce Native Concurrency

This document records the current behavior of the native Perforce transport and the plan to restore real parallel request execution.

## Status

As of April 14, 2026, the native Perforce transport now supports true concurrent request execution.

The native pool has been refactored to use multiple worker threads plus per-key reusable handle pools. The managed layer still calls into this through blocking native entry points wrapped by `Task.Run(...)`, so the transport is now concurrent even though the interop boundary is not yet fully non-blocking.

## Glossary

- **Connection key**: The native pool currently builds this as `port:user:client`. For raw-output requests it appends `:raw`, so raw and tagged requests do not share the same cached handle.
- **ClientApi**: The Perforce C++ API object used to configure a session and execute `Run(...)` calls against the server.
- **Tagged output**: Perforce protocol mode enabled with `SetProtocol("tag")`, used here for structured JSON-friendly records.
- **Raw output**: Untagged command execution used for commands such as `diff`, `diff2`, or `print` where plain text output is preferred.
- **Handle**: One initialized `ClientApi` instance plus its associated native connection state.
- **Per-key sub-pool**: The current model for a `(port,user,client,mode)` key. Each key owns multiple reusable handles instead of a single cached handle.

## Implemented Architecture

The current implementation has these concurrency characteristics:

1. `P4ConnectionPool` owns a bounded worker set instead of a single worker thread.
2. The worker count is hardware-aware, with a current range of 2-4 worker threads.
3. Each connection key maps to a per-key handle pool instead of a single `ClientApi` instance.
4. Same-key requests can run concurrently when the key still has spare handle capacity.
5. The pool enforces a current max of 4 live handles per key and 8 live handles overall.
6. Cancelled in-flight requests discard their native handle so the next request gets a clean replacement.

In practice, that means:

- Requests against different keys can overlap on different worker threads.
- Requests against the same key can also overlap, subject to the current per-key handle cap.
- Tagged and raw requests remain isolated because raw requests still use a distinct `:raw` connection key suffix.
- The exported `p4_pool_run_*_ex(...)` functions still wait on `future.get()`, so the caller thread remains blocked until request completion.

## Previous Limitation

Before this refactor, the native pool had three serialization points:

1. One global worker thread.
2. One global request queue feeding that single worker.
3. One cached `ClientApi` handle per connection key.

That design meant the app could issue concurrent managed work, but native execution still collapsed back to serialized request handling.

## Why This Matters

The codebase already has legitimate fan-out call sites. For example:

- Pending changelist detail loading starts opened, shelved, and unresolved requests together.
- Refresh coordination starts multiple tool refreshes together.
- Batch status queries intentionally split opened and unresolved work into separate tasks.

Those paths can now benefit from real native overlap instead of just asynchronous orchestration in managed code.

## Implemented Safeguards

- Per-key handle pools are bounded.
- Total live handles across the pool are bounded.
- Cancelled handles are dropped instead of being returned to the idle pool.
- The exported native API surface stayed unchanged, so managed callers did not need to change.

## Remaining Work

### Observability
- Record queue wait time, execution time, and pool acquisition time in command telemetry.
- Include connection key and whether a request reused or created a native handle.
- Surface enough telemetry in the Command Log to confirm overlap during manual testing.

### Managed async cleanup
- Revisit the `Task.Run(() => Run(...))` wrappers after native concurrency is fixed.
- Prefer a completion model that does not require blocking a .NET thread per native request if practical.

These are now follow-up improvements rather than blockers to concurrency.

## Invocation Plumbing Consolidation (April 22, 2026)

The managed native-pool wrapper has also been refactored to reduce repeated unmanaged invocation scaffolding in `PerforceConnectionPool`.

Shared internal helpers now own common lifecycle concerns:

- `NativeArgumentArray`: single argv allocation/free implementation.
- `NativeCallbackRegistration`: callback state + `GCHandle` lifecycle.
- `NativeRequestRegistration`: command-id to native-request-id registration/removal.
- `InvokePooledCommand(...)`: common rc handling, cancellation mapping, and captured exception behavior.

As a result, these methods are now thin wrappers around shared invocation infrastructure:

- `RunDetailed(...)`
- `RunWithProgressDetailed(...)`
- `RunRawDetailed(...)`
- `RunWithInputDetailed(...)`

This consolidation lowers maintenance risk when adding native command variants and helps keep cancellation/callback behavior consistent (super important).

## Cancellation Callback Hardening (April 22, 2026)

Additional cancellation hardening was implemented after sync-cancel crash investigation:

1. `DiscardConnection(...)` clears `SetBreak(nullptr)` before finalization so keepalive callbacks are not left attached during teardown.
2. `JsonUser` now uses a `CallbackSink` that:
   - stops accepting new output/progress/input callbacks during shutdown, and
   - waits for in-flight callback invocations to complete before returning.
3. Managed callback dispatch (`PerforceConnection`) now:
   - safely ignores late/invalid callback handles, and
   - captures callback exceptions so they do not cross the native boundary.
4. Native pool teardown ordering now ensures `JsonUser` is destroyed before discard/finalization decisions run in `ExecuteRequest(...)`.

The key reason is that `ClientUser::CanParallelProgress()` can run progress callbacks from child threads during parallel operations, so callback and progress-state lifetimes must be treated as truly concurrent.

## Validation Plan

The refactor should be considered complete only after all of the following are verified:

1. Two or more requests against different connection keys overlap in time.
2. Two or more requests against the same connection key overlap in time when the per-key pool has spare handles.
3. Cancellation still works for queued and in-flight requests.
4. Raw, tagged, progress, and input-driven commands still behave correctly.
5. Connection reuse still works and does not leak `ClientApi` instances.

## Verification Completed In This Change

- Native bridge rebuild succeeded via `native\build.bat`.
- Managed packaging succeeded via `dotnet build B4U.Perforce\B4U.Perforce.csproj -nologo --no-restore -m:1 --disable-build-servers`.
- App build succeeded via `dotnet build B4U\B4U.csproj -nologo --no-restore -m:1 --disable-build-servers`.

Runtime concurrency timing was not instrumented in this change, so telemetry-backed overlap confirmation remains future work.

Practical manual checks now exist in the app:

- Syncing several visible files in Nav triggers a bounded parallel post-sync `fstat` refresh.
- Refreshing Nav with multiple expanded depot directories triggers bounded parallel branch refreshes instead of a purely serial depth-first walk.

Both should produce overlapping same-key `fstat` entries in the Command Log.

## Related Files

- `native/perforce_native.cpp`
- `native/pool.cpp`
- `native/json_user.cpp`
- `B4U.Perforce/Native/PerforceConnection.cs`
- `B4U.Perforce/PerforceService.cs`
- `B4U/ViewModels/Tools/Pending/PendingChangeDetailsViewModel.cs`
- `B4U/Services/RefreshCoordinator.cs`
