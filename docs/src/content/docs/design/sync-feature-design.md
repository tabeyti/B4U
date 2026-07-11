# Sync Feature Design

This design note records the current sync architecture. For user-facing behavior, see [Syncing](../features/syncing.md).

## Current Scope

B4U sync supports:

- Get Latest from supported file/path contexts.
- Get Revision dialog for targeted revision and changelist syncs.
- Shared flat file-grid preview UI for targeted sync result review.
- Live sync by default for UI-triggered sync operations; preview runs only when the user explicitly requests it.
- Progress queue integration with scanning, deleting, and transferring phases.
- Native Perforce progress callbacks through the managed/native bridge.
- Streamed live sync output records for delete/copy totals during non-preview sync.
- Cancellation for active native sync requests.
- Post-sync refresh plans for affected tools.

Date/time revision selection, generic label revision selection, and queued scheduled syncs remain future enhancements.

## Design Principles

- UI sync flows should use one orchestration path through `SyncWorkflowService`.
- Explicit preview and live sync must use the same effective paths, revision, and options.
- Changelist-filtered syncs resolve the changelist file list first and intersect it with the requested sync paths.
- Live sync output records are counted as they arrive so transfer/delete denominators are available before the native copy/delete phase advances.
- Native progress callbacks drive activity, phase changes, and progress totals during live sync.
- ViewModels should route sync actions through workflow services instead of calling `PerforceService` directly.
- Refresh behavior should be expressed as a `RefreshPlan` rather than hard-coded tool fan-out.

## Flow

1. A context menu, dialog, or tool action requests a sync.
2. `SyncWorkflowService` creates a progress item in scanning mode.
3. The live sync runs through `PerforceServiceExtensions.Sync`.
4. Streamed sync output records update planned delete/copy counts as files are discovered.
5. Native callbacks update the accumulator from worker threads.
6. The workflow samples progress and posts UI updates.
7. On completion or failure, the workflow refreshes affected tools and records diagnostics.

## Components

| Component | Responsibility |
|-----------|----------------|
| `SyncWorkflowService` | UI-facing sync orchestration, progress queue updates, cancellation, notifications, and refresh. |
| `PerforceServiceExtensions.Sync` | Perforce preview/live sync command construction, streamed output counting, action classification, parsing, and native progress mapping. |
| `SyncRecord` | Per-file sync result. |
| `SyncPreviewSummary` | Preview-derived file totals, transfer totals, delete totals, bytes, and records. |
| `SyncProgress` | Immutable progress snapshot consumed by UI code. |
| `SyncProgressAccumulator` | Thread-safe progress state updated by native callbacks and sampled by UI orchestration. |
| `NativeTransferProgressMapper` | Native callback mapping into managed progress updates. |
| `GetRevisionDialogViewModel` | Dialog options and preview UI for targeted syncs. |
| `FlatFileGridAdapter` | Composable filtering and pagination adapter used when a dialog or document cannot inherit the tool-grid base class. |
| `RefreshCoordinator` | Refresh plan execution after sync. |

## Entry Points

| Tool/Feature | Sync Actions |
|--------------|--------------|
| Nav | Get Latest, Get Revision, remove from workspace. |
| History | Sync to a selected revision or changelist context. |
| Change Details | Sync submitted files to selected changelist revisions. |
| Pending opened files | Get Latest or Get Revision where file state allows it. |
| Labels | Sync workspace content to a selected label. |

## Progress Semantics

Progress phases are intentionally user-facing and stable:

- scanning: explicit preview and live sync request setup;
- deleting: local removals discovered by explicit preview or native progress;
- transferring: content transfer callbacks;
- complete, failed, or cancelled: terminal states.

Delete and transfer counts are tracked separately so deletion-heavy operations do not collapse into misleading transfer progress. Zero-progress snapshots are valid during phase boundaries.

## TODO

- Add date/time and generic label revision selectors.
- Add generated context-menu documentation for sync actions.
- Consider reusing existing dialog preview results when correctness can be preserved without stale plans.
