# Syncing

Syncing updates the active workspace from the depot. B4U routes UI sync requests through `SyncWorkflowService` so context menus, dialogs, progress reporting, cancellation, refresh behavior, and diagnostics stay consistent.

## Current Capabilities

- Get Latest from supported Nav, History, Change Details, and Pending contexts.
- Get Revision dialog for revision-number, changelist-number, force, safe-update, and preview-style workflows.
- Get Revision preview results use the shared flat file grid with text filtering and pagination.
- Direct live sync execution with progress queue integration for scanning, delete, and transfer phases.
- Native Perforce progress callbacks through the `B4U.Perforce` native bridge.
- Cancellation for active native sync requests.
- Post-sync refresh plans for affected tools and visible file status.
- Command Log visibility for preview, sync, and diagnostic output.

## Live Sync Flow

B4U starts live UI sync operations immediately. This avoids issuing the same potentially expensive depot query twice while native callbacks provide current activity and transfer progress.

High-level flow:

1. Start a progress item for the requested paths.
2. Run the live sync with native progress callbacks and cancellation.
3. Accumulate phase, current-file, completed-file, and byte-transfer state from the callbacks.
4. Sample the accumulator onto the UI progress queue.
5. Notify when the request is already current and refresh affected tools after completion.

The explicit Preview option in Get Revision remains available when the user wants to inspect a plan without applying it. It is separate from the direct live-sync path.

## Entry Points

| Source | Typical Sync Actions |
|--------|----------------------|
| Nav | Get Latest, Get Revision, remove from workspace. |
| History | Sync to selected revision or changelist context. |
| Change Details | Get a submitted file revision from the selected changelist. |
| Pending opened files | Get Latest or Get Revision for opened file contexts when available. |
| Labels | Sync workspace content to a selected label. |

## Get Revision Dialog

The Get Revision dialog supports targeted sync options. Current common options include:

| Option | Purpose |
|--------|---------|
| Changelist | Sync to a specific changelist number. |
| Revision | Sync to a specific file revision number. |
| Force | Replace files even when the workspace already has the revision. |
| Safe Update | Avoid overwriting local changes. |
| Preview | Inspect planned sync results before applying. |

Date/time and label-specific revision selectors are still future enhancements for the generic dialog surface, although labels have a dedicated sync-to-label workflow.

## Progress Model

The sync progress model combines native callbacks and UI sampling:

- `SyncProgressAccumulator` stores thread-safe latest progress state.
- Native callbacks update the accumulator from worker threads.
- `SyncWorkflowService` samples progress on a timer and posts UI updates to the progress queue.
- Delete counts and transfer counts are tracked separately so delete-heavy syncs do not look stuck.
- Zero-progress snapshots are valid and do not fault the UI.

## Architecture

| Component | Responsibility |
|-----------|----------------|
| `PerforceServiceExtensions.Sync` | Live sync, action classification, and native progress consumption. |
| `SyncRecord` | Parsed per-file sync output. |
| `SyncProgress` / `SyncProgressAccumulator` | Live progress state and thread-safe accumulation. |
| `SyncWorkflowService` | UI orchestration, progress queue integration, cancellation, notifications, and refresh. |
| `GetRevisionDialogViewModel` | User-facing revision sync options and preview UI. |
| `FlatFileGridAdapter` | Composable filtering and pagination adapter for dialog/tool file grids that cannot inherit the tool-oriented grid base class. |
| `RefreshCoordinator` | Tool refresh plans after sync operations. |

## Functional Validation

Sync has unit and functional coverage for preview summaries, progress mapping, cancellation, no-op syncs, and native bridge behavior. Functional tests are environment-gated because they require seeded Perforce infrastructure.

Use `scripts/b4u.ps1` for local validation when code changes are involved. Documentation-only updates do not require a build.

## TODO

- Add date/time revision selection.
- Add label revision selection to the generic Get Revision dialog.
- Consider a sync queue for very large or repeated operations.
- Maybe add scheduled/background sync with different notification behavior from user-initiated sync.
- Maybe coalesce duplicate queued sync requests by path/revision/options.
- Maybe add explicit safety checks before destructive `#0` or force-sync operations.
- Maybe reuse explicit preview results when a user previews and immediately confirms the same sync.
- Maybe add richer cancellation and retry behavior for stalled or partially completed transfers.
- Maybe expand diagnostics for long sync phases, missing callbacks, and record/progress mismatches.
- Maybe add post-sync workspace cleanup hooks for stale file caches, diff snapshots, and related status state.
- Document exact context-menu availability once the context-menu docs are generated from the same source as the menus.
