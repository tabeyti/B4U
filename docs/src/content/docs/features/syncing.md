# Syncing Feature

**Status**: Active

## Overview

Syncing functionality updates the local workspace with files from the depot. This feature provides:

- **Get Latest**: Quick sync to head revision
- **Get Revision Dialog**: Advanced sync with revision specifiers
- **Progress Tracking**: Real-time progress feedback
- **Status Updates**: Automatic refresh of file statuses after sync

---

## Planned Features

### Get Latest

Quick sync to head revision:
- Context menu action in Nav, Pending (opened files)
- Syncs selected files/folders to `#head`
- Updates out-of-date indicators after completion

### Get Revision Dialog

Advanced sync with options:

| Option | Description |
|--------|-------------|
| Changelist | Sync to specific CL number |
| Revision | Sync to specific revision number |
| DateTime | Sync to point in time (later) |
| Label | Sync to label (later) |
| Force | Replace even if already have revision |
| Safe Update | Don't overwrite local changes |
| Preview | Show files that would be synced |

#### TODO
* Preview list needs to be the standard: treedatagrid, pagination, filtering

### Preview Mode

Before syncing, show:
- Files to be added/updated/deleted
- Paginated grid with filtering
- File count and total size

---

## Context Menu Integration

### Nav Tool

| Action | Description |
|--------|-------------|
| Get Latest | Sync to head |
| Get Revision... | Open dialog |

### History Tool

| Action | Description |
|--------|-------------|
| Get Revision... | Sync to selected CL with option to limit to CL's files |

### Change Details Tool

| Action | Description |
|--------|-------------|
| Get This Revision | Sync specific file to its revision in this CL |

### Pending Tool (Opened Files)

| Action | Description |
|--------|-------------|
| Get Latest | Sync to head (only if not at HEAD) |
| Get Revision... | Open dialog |

---

## Progress Tracking

P4V-style progress behavior:

1. **Initial scan**: Indeterminate progress while calculating changes
2. **Deletion phase**: Removing files to be replaced
3. **Transfer phase**: "Copying X of Y files" with determinate progress
4. **Cancellation**: Active sync operations can be cancelled from the global progress queue

### Native API Integration

Uses P4 API ClientProgress callbacks:
- `ClientProgress::Description()` - Phase description
- `ClientProgress::Total()` - Total items/bytes
- `ClientProgress::Update()` - Progress updates
- `ClientProgress::Done()` - Completion

Current implementation:
- Native `ClientProgress` events are bridged from `native/perforce_native.cpp`
- `B4U.Perforce.Native.PerforceConnectionPool` exposes those events to managed code
- `PerforceServiceExtensions.Sync` consumes live native progress during `p4 sync`
- `SyncWorkflowService` runs sync jobs through `ProgressQueueViewModel`
- `SyncWorkflowService` runs a mandatory `p4 sync -n` preview summary before live sync for all UI sync flows (`Get Latest`, `Sync Revision`)
- Preview summary totals (files + transfer bytes) are seeded into `SyncProgressAccumulator` before the first live callback so progress starts with stable denominators
- A zero-row preview is treated as already current and skips the real sync
- Cancelling the active progress item aborts the native sync request
- `JsonUser::CanParallelProgress()` is enabled so parallel transfer threads also report progress back through the native bridge
- Native request workers now always resolve their request promise even if a request-processing exception occurs, preventing caller-side waits from hanging indefinitely
- The native connection pool owns the P4 API library lifetime for the duration of the pool, so cancelling a sync no longer tears global P4 state down while other pooled `ClientApi` handles still exist

### Performance Optimizations

**Decoupled Accumulator Architecture**: The sync system uses a decoupled progress architecture
to avoid UI thread flooding:

1. **Worker Thread Callbacks**: Native P4 API progress callbacks invoke `Action<PerforceProgressUpdate>`
   directly on the worker thread via `RunNativeWithProgressCallbackAsync`, bypassing `Progress<T>`
   which would capture and marshal to the UI `SynchronizationContext`.

2. **Thread-Safe Accumulator**: `SyncProgressAccumulator` holds the latest progress state with
   lock-protected reads/writes. Native callbacks update it without any UI thread involvement.

3. **UI Timer Sampling**: `SyncWorkflowService` runs a `System.Timers.Timer` at 100ms intervals
   (10 samples/sec) that reads accumulator snapshots and posts UI updates via `Dispatcher.UIThread.Post()`.

This architecture mirrors P4V's approach (observed via Process Explorer): work threads handle P4
operations while the UI thread only receives periodic sampled updates.

**Deletion Phase Counting**: The P4 API sends one `ClientProgress` callback per deleted file
with `Total=1` each time. `SyncProgressState.DeletesCompleted` tracks deletions incrementally
to show accurate "Deleting X of Y files" progress.

**Phase Isolation**: Delete counts are tracked separately from transfer counts. When sync moves
from delete callbacks into real file transfer callbacks, the managed accumulator clears the stale
delete-only counters and surfaces transfer progress instead of staying visually stuck on deletion.

**Zero-Progress Guardrails**: UI progress math now tolerates `0%` and `0 bytes transferred` snapshots
without throwing. This prevents the sampled UI update loop from faulting during the delete-to-transfer
handoff when transfer totals are known but no bytes/files have advanced yet.

**Preview-Authoritative Totals**: Once preview totals are seeded, native callback totals are treated as
advisory only. Live callbacks continue to drive phase changes and completion counts, but operation-level
`FilesTotal`/`BytesTotal` remain preview-derived so per-file KB callback payloads do not collapse totals.

---

## Architecture

### Components

| Component | Purpose |
|-----------|---------|
| `ISyncService` | Sync operation interface |
| `SyncService` | Implementation |
| `GetRevisionDialogViewModel` | Dialog VM |
| `SyncRecord` | Per-file sync result |
| `SyncProgress` | Progress tracking |

### Service Interface

```csharp
public interface ISyncService
{
    Task<SyncResult> SyncAsync(
        IReadOnlyList<string> paths,
        SyncOptions options,
        IProgress<SyncProgress>? progress = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<SyncRecord>> PreviewSyncAsync(
        IReadOnlyList<string> paths,
        SyncOptions options,
        CancellationToken ct = default);
}
```

---

## Post-Sync Updates

After sync completion:
- Update out-of-date indicators in Nav
- Update file statuses in Pending (opened files)
- Refresh affected tool views
- Nav status refresh now uses bounded parallel `fstat` fan-out, so syncing several visible files is a practical way to confirm same-key overlap in the Command Log

---

## Functional Validation

Sync now has environment-gated functional tests in `B4U.Tests` that exercise the managed
`PerforceService` to native bridge against a seeded Perforce workspace.

Covered scenarios:
- No-op sync returns promptly when files are already current
- Rolling a workspace forward across seeded history reports delete progress and transfer progress
- Cancelling an active sync returns control instead of hanging forever
- Unit regression coverage validates that `ProgressViewModel` handles zero-progress sync updates without exceptions

Test gating:
- Tests are skipped unless a seed config and manifest are available
- Override discovery with `B4U_SYNC_TEST_SEED_CONFIG` and `B4U_SYNC_TEST_SEED_MANIFEST` if needed

Recommended command:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet test B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers --filter PerforceSyncFunctionalTests
```

---

## TODO / Planning

## Preview-First Sync Progress Plan

### Decision

The UI sync flow should no longer rely on native `ClientProgress` callbacks to discover the total
number of files or total bytes for the overall operation. The callback stream is still useful for
phase changes, per-file activity, and cancellation, but it does not reliably provide whole-operation
totals during `p4 sync`.

The new source of truth for `FilesTotal` and `BytesTotal` must be a mandatory `p4 sync -n` preview
executed immediately before the real sync. This is the same pattern used in B4U and should become
the standard behavior for all UI-initiated sync operations in B4U.

### Problem Statement

Current behavior:
- `SyncWorkflowService.RunSyncWithProgressAsync(...)` starts the progress queue item and immediately
  launches `SyncWithAccumulatorAsync(...)`.
- `SyncWithAccumulatorAsync(...)` depends on native progress callbacks to populate totals.
- `PerforceServiceExtensions.ApplyNativeUpdate(...)` only receives reliable whole-operation totals
  when the P4 API emits `ProgressTypeFiles` / `Files` / `Items` / `Dirs` style progress records.
- In real sync runs, the callback stream often contains only `ReceiveFile` / `SendFile` progress
  with KB/MB units for the current file.
- This causes UI progress to show valid phase changes but inaccurate `X of Y files` and misleading
  byte totals.

Observed consequence:
- Functional tests prove callbacks exist.
- The UI progress queue still shows inaccurate status because the native callback payload shape is
  insufficient for operation-level totals.

### Target Behavior

For every UI-initiated sync:
1. Run `p4 sync -n` first using the exact same path list, revision specifier, and sync flags as the
   real sync, except with `Preview = true`.
2. Parse preview results into a deterministic plan summary:
   - total files to affect
   - total bytes for files that will be transferred
   - delete count
   - transfer count
3. Start the real sync only after preview succeeds.
4. Seed the live progress state with preview totals before the first native callback arrives.
5. Use native callbacks only to advance progress through phases and current file activity.
6. Keep cancellation support for the real sync unchanged.
7. Treat a zero-result preview as "already current" and do not launch the real sync.

### Scope

In scope:
- `Get Latest`
- `Sync Revision`
- Any path that currently funnels through `SyncWorkflowService.RunSyncWithProgressAsync(...)`

Out of scope for this change:
- Reworking native callback bridging
- Adding a second progress mechanism to the P4 native layer
- Large UI redesign of the Get Revision preview grid
- Non-UI programmatic sync callers unless they explicitly choose to adopt preview-first behavior later

### Design Principles

- Preview and execution must use the same effective request.
- The preview summary is authoritative for totals.
- Native callback data is advisory for activity, not authoritative for totals.
- Avoid double-parsing business logic in the UI layer when the Perforce layer can own it.
- The user should see an explicit preview/scanning phase before transfer begins.
- If preview fails, abort before the real sync starts.
- If preview succeeds and real sync fails, preserve preview totals in the final error state so logs
  and debugger inspection remain meaningful.
- During transfer, treat `ReceiveFile` / `SendFile` KB/MB callbacks as per-file subprogress and use
  their `Done` flag to infer completed transferred files when whole-operation file counts are absent.

### Proposed Architecture Changes

#### 1. Introduce a sync preview summary model

Add a dedicated summary type in `B4U.Perforce/Models/` or `B4U.Perforce/Records/`:

Suggested shape:

```csharp
public sealed class SyncPreviewSummary
{
    public int TotalFiles { get; init; }
    public int TransferFiles { get; init; }
    public int DeleteFiles { get; init; }
    public long TotalTransferBytes { get; init; }
    public IReadOnlyList<SyncRecord> Records { get; init; } = [];
}
```

Rules:
- `TotalFiles` = total preview rows returned.
- `TransferFiles` = rows whose action implies file content transfer.
- `DeleteFiles` = rows whose action implies local removal.
- `TotalTransferBytes` = sum of `SyncRecord.FileSize` only for transfer-like actions.
- The raw `Records` collection should be retained for downstream decisions and testing.

#### 2. Add a Perforce-layer helper that computes the summary

Add a method near `SyncPreviewAsync(...)` in
`B4U.Perforce/Extensions/PerforceServiceExtensions.Sync.cs`.

Suggested API:

```csharp
public static async Task<SyncPreviewSummary> GetSyncPreviewSummaryAsync(
    this PerforceService svc,
    IReadOnlyList<string> paths,
    string? revision = null,
    SyncOptions? options = null,
    CancellationToken cancellationToken = default)
```

Implementation notes:
- Internally call the existing preview path instead of duplicating request construction logic.
- Reuse the same option handling (`Force`, `SafeUpdate`, revision suffixes, etc.).
- Do not route this through the native progress callback path. Preview is a planning step.
- Keep the action classification helper in the Perforce layer, not the UI layer.

#### 3. Add action classification helpers

The preview summary must classify actions consistently. Add an internal helper in
`PerforceServiceExtensions.Sync.cs` to map `SyncRecord.Action` into one of:
- delete
- transfer
- metadata-only / unknown

Expected first-pass classification:
- Delete-like: actions containing `deleted`, `delete`, `removed`
- Transfer-like: actions containing `added`, `updated`, `refresh`, `replaced`
- Unknown actions should default to counting toward `TotalFiles` but not `TotalTransferBytes` until
  confirmed by tests/logging

Important:
- The agent implementing this must inspect real preview output strings before finalizing the helper.
- The classification helper must be unit tested with representative action strings.

#### 4. Seed live sync progress from preview totals

Extend the sync progress plumbing so the live accumulator can start with known totals before native
callbacks arrive.

Recommended change:
- Add a method to `SyncProgressAccumulator` to initialize totals without marking progress complete.

Suggested API:

```csharp
public void SeedTotals(int filesTotal, long bytesTotal)
```

Behavior:
- Set `FilesTotal` and `BytesTotal`
- Leave `FilesCompleted`, `BytesTransferred`, and phase untouched unless explicitly required
- Increment accumulator version so the UI sampler picks up the seeded totals

Alternative:
- Expand `Update(...)` call sites to pass preview totals in the initial scanning snapshot

The key requirement is that the very first visible progress state after preview should already know:
- total file count
- total transfer bytes

#### 5. Rewrite the UI sync orchestration to be preview-first

Update `B4U/Services/Workflows/SyncWorkflowService.cs`, specifically `RunSyncWithProgressAsync(...)`.

New high-level flow:
1. Start progress item with "Scanning for files to sync..."
2. Run preview summary call
3. If preview summary has `TotalFiles == 0`:
   - notify "already current"
   - do not launch real sync
   - return success immediately
4. Seed accumulator / progress state from preview totals
5. Start sampling timer
6. Launch real sync
7. During live sync:
   - keep `FilesTotal` and `BytesTotal` from preview as the authoritative totals
   - allow native callbacks to update phase, current file, current action, bytes transferred, and
     completed counts
8. Stop timer, perform refresh, notify success/failure

Important implementation detail:
- Preview should happen before the timer starts unless you want preview itself to be part of the
  sampled progress loop.
- The simpler option is:
  - show indeterminate scanning message during preview
  - after preview returns, seed totals
  - then start the timer and actual sync

#### 6. Prevent native callbacks from overwriting preview totals incorrectly

The current native mapping uses `Math.Max(...)` on `FilesTotal` and `BytesTotal`. That was a best
effort when callback totals were all we had. Once preview totals are authoritative, that behavior
must be revisited.

Expected adjustment:
- If preview totals have been seeded, native per-file receive KB totals must not shrink or replace
  the operation-level totals.
- `BytesTransferred` can still be advanced from live callbacks.
- `FilesCompleted` can still be advanced from live callbacks and/or parsed sync output.
- `FilesTotal` and `BytesTotal` should remain preview-derived unless the live callback provides a
  larger, clearly operation-level total that is semantically the same metric.

Practical rule for the implementing agent:
- Treat preview totals as locked operation totals.
- Treat native callback `total/current` as progress increments, not as a source of truth for
  operation totals, unless callback type/units explicitly indicate whole-operation file counts.

#### 7. Make phase messaging consistent with preview-first behavior

Update progress semantics in `SyncWorkflowService` so the user sees:
- Preview phase: "Scanning sync targets"
- Delete phase: "Deleting X of Y files"
- Transfer phase: "Copying X of Y files"

Clarification:
- `Y` should be the total number of files in the sync plan, not whatever the native callback stream
  happens to expose
- If desired, delete-specific messaging can use `DeleteFiles` while transfer messaging uses
  `TransferFiles`, but this should be an explicit choice, not an accidental side effect

Recommendation:
- First implementation should keep one stable denominator for the whole operation:
  `TotalFiles`
- A later enhancement can split delete and transfer denominators more precisely if the UX benefits
  are proven

### Detailed File-by-File Work Plan

#### `B4U.Perforce/Extensions/PerforceServiceExtensions.Sync.cs`

Tasks:
- Add preview summary type usage
- Add `GetSyncPreviewSummaryAsync(...)`
- Add action classification helper(s)
- Add byte summation logic from preview records
- Update sync progress mapping comments to clarify that native totals are not authoritative for
  whole-operation totals

Expected result:
- One place in the Perforce layer can answer: "How many files and bytes will this sync touch?"

#### `B4U.Perforce/Models/SyncProgressAccumulator.cs`

Tasks:
- Add a seeding API for preview totals or equivalent initialization path
- Ensure the seeded snapshot becomes visible to the UI before live sync callbacks arrive

Expected result:
- The UI can display determinate totals immediately after preview succeeds

#### `B4U.Perforce/Models/SyncProgress.cs`

Possible tasks:
- If the implementing agent needs extra fields for phase-specific denominators or preview provenance,
  add them here carefully
- Do not widen this model unless the additional fields are clearly used by the UI

Expected result:
- Minimal surface-area change unless additional metadata is required

#### `B4U/Services/Workflows/SyncWorkflowService.cs`

Tasks:
- Refactor `RunSyncWithProgressAsync(...)` to perform preview before real sync
- Replace the current "fire sync immediately" orchestration
- Handle preview-empty and preview-failure cases explicitly
- Seed totals into the accumulator before starting the real sync
- Keep cancellation semantics unchanged for the actual sync request
- Decide whether preview itself should be cancellable through the same queue item

Recommendation:
- Use the same queue item and same `progressViewModel.CancellationToken`
- If cancellation is requested during preview, abort before launching real sync

Expected result:
- All UI sync entry points inherit accurate totals automatically

#### `B4U/ViewModels/Dialogs/GetRevisionDialogViewModel.cs`

Tasks:
- Reuse the new summary helper for dialog preview if it meaningfully reduces duplicated logic
- Optionally surface total file count / total size in the dialog from the same summary object

Important:
- Do not block the main preview-first sync work on dialog polish
- Dialog reuse is desirable but secondary

Expected result:
- Shared preview logic instead of two divergent implementations

#### Tests in `B4U.Tests/`

Add or update tests in three layers:

1. Perforce-layer preview summary tests
- Validate action classification
- Validate file count aggregation
- Validate byte summation
- Validate zero-result preview summary

2. Sync workflow orchestration tests
- Preview-empty does not launch real sync
- Preview success seeds totals before real sync starts
- Preview failure aborts the operation cleanly
- Cancellation during preview prevents launching the real sync

3. Functional sync tests
- Real sync after preview-first orchestration still completes
- UI-facing totals reflect preview totals even when native callbacks only emit per-file KB progress

### Acceptance Criteria

The change is done when all of the following are true:
- A UI-triggered sync always runs preview before the real sync
- The progress queue shows a stable total file count derived from preview
- The progress queue shows a stable total byte count derived from preview
- Native callback streams that only emit per-file KB progress no longer cause `0/0` file counts
- A no-op preview skips the real sync and reports "already current"
- Cancellation still aborts the real sync request
- Existing post-sync refresh behavior remains intact
- The dialog preview and UI sync flow do not disagree about file count and total size for the same request

### Validation Plan

#### Unit / integration validation

Run:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet build B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers /p:BuildProjectReferences=false /p:UsedAvaloniaProducts=
dotnet test B4U.Tests\B4U.Tests.csproj -nologo --no-build -m:1 --disable-build-servers /p:BuildProjectReferences=false /p:UsedAvaloniaProducts= --filter Sync
```

#### Manual validation

Use a seeded workspace and confirm:
- Preview stage appears before sync starts
- Get Latest on a known large sync shows non-zero total files before the first file copy begins
- Delete-heavy syncs show correct totals
- Transfer-heavy syncs show correct totals
- No-op sync does not perform the real sync
- Cancel during preview behaves sensibly
- Cancel during live sync still aborts the native request

#### Logging expectations

Add temporary debug logging if needed for the implementation pass:
- preview summary totals
- whether real sync was skipped after preview
- seeded accumulator totals
- final live sync totals and completion counts

These logs should be removable once the behavior is verified.

### Risks / Implementation Traps

- Running preview and real sync with mismatched arguments will produce misleading progress totals.
- Preview byte totals may not equal actual network bytes transferred if compression or metadata-only
  operations are involved. That is acceptable; the goal is accurate logical sync progress, not wire
  telemetry.
- Action classification may miss uncommon sync action strings on first pass.
- If `SyncRecord.FileSize` is absent or zero for some preview rows, those rows must still count toward
  file totals even if they do not contribute to byte totals.
- A large preview result set may add latency before sync begins. This is expected and acceptable for
  accurate progress.
- Do not accidentally double-run preview in the Get Revision dialog plus sync workflow path if both
  layers are invoking preview independently. The implementing agent must decide whether to:
  - reuse an existing dialog preview result, or
  - always run a fresh preview in the sync workflow for correctness

Recommendation:
- The first implementation should always run a fresh preview inside the sync workflow immediately
  before real sync. That keeps the progress plan authoritative and avoids stale dialog preview data.

### Suggested Implementation Sequence

1. Add preview summary model and helper in the Perforce layer
2. Add tests for preview aggregation and action classification
3. Add accumulator seeding support
4. Refactor `SyncWorkflowService.RunSyncWithProgressAsync(...)` to preview first
5. Update or add orchestration tests
6. Run functional validation against seeded workspace
7. Optionally refactor `GetRevisionDialogViewModel` to reuse the same summary helper

### Explicit Non-Goals For The First Pass

- Do not redesign the dialog preview UI
- Do not invent synthetic total bytes from native callbacks
- Do not delay this work trying to get perfect phase-specific denominators
- Do not block on native bridge changes unless preview-first somehow proves insufficient

### Implementation Tasks

1. **Phase 1: Core Infrastructure**
   - Done: create `SyncRecord` and `SyncProgress` types
   - Done: add `SyncAsync` to `PerforceServiceExtensions`
   - Done: implement native progress callbacks

2. **Phase 2: Get Latest**
   - Done: add context menu actions
   - Done: implement basic sync without dialog

3. **Phase 3: Get Revision Dialog**
   - Done: create dialog VM and View
   - Done: implement revision specifier options
   - Done: add preview functionality

4. **Phase 4: Progress UI**
   - Done: integrate with `ProgressQueueViewModel`
   - Done: show real-time native file transfer progress
   - Done: support cancellation

### Future Enhancements
- DateTime revision specifier
- Label revision specifier
- "Remove files not in label" option
- Sync queue for large operations
