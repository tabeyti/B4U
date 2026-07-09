# Sync Feature Design

This design note records the current sync architecture. For user-facing behavior, see [Syncing](../features/syncing.md).

## Current Scope

B4U sync supports:

- Get Latest from supported file/path contexts.
- Get Revision dialog for targeted revision and changelist syncs.
- Shared flat file-grid preview UI for targeted sync result review.
- Preview-first planning before UI-triggered live sync operations, with a bounded fallback when server-side preview is too slow.
- Progress queue integration with scanning, deleting, and transferring phases.
- Native Perforce progress callbacks through the managed/native bridge.
- Cancellation for active native sync requests.
- Post-sync refresh plans for affected tools.

Date/time revision selection, generic label revision selection, and queued scheduled syncs remain future enhancements.

## Design Principles

- UI sync flows should use one orchestration path through `SyncWorkflowService`.
- Preview and live sync must use the same effective paths, revision, and options.
- Changelist-filtered syncs resolve the changelist file list first and intersect it with the requested sync paths.
- Preview-derived totals are authoritative for operation-level file and byte counts when the preview completes before the workflow timeout.
- Native progress callbacks drive activity and phase changes, but do not replace preview totals.
- ViewModels should route sync actions through workflow services instead of calling `PerforceService` directly.
- Refresh behavior should be expressed as a `RefreshPlan` rather than hard-coded tool fan-out.

## Flow

1. A context menu, dialog, or tool action requests a sync.
2. `SyncWorkflowService` creates a progress item in scanning mode.
3. The Perforce layer runs a preview and returns `SyncPreviewSummary`.
4. If the automatic workflow preview exceeds the bounded timeout, B4U cancels the preview and continues to live sync without preview totals.
5. If the summary is empty, B4U reports that the workspace is already current and skips the live sync.
6. The workflow seeds `SyncProgressAccumulator` with preview totals when a preview summary is available.
7. The live sync runs through `PerforceServiceExtensions.Sync`.
8. Native callbacks update the accumulator from worker threads.
9. The workflow samples progress and posts UI updates.
10. On completion or failure, the workflow refreshes affected tools and records diagnostics.

## Components

| Component | Responsibility |
|-----------|----------------|
| `SyncWorkflowService` | UI-facing sync orchestration, progress queue updates, cancellation, notifications, and refresh. |
| `PerforceServiceExtensions.Sync` | Perforce preview/live sync command construction, action classification, parsing, and native progress mapping. |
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

- scanning: preview and request setup;
- deleting: local removals discovered by preview/native progress;
- transferring: content transfer callbacks;
- complete, failed, or cancelled: terminal states.

Delete and transfer counts are tracked separately so deletion-heavy operations do not collapse into misleading transfer progress. Zero-progress snapshots are valid during phase boundaries.

## TODO

- Add date/time and generic label revision selectors.
- Add generated context-menu documentation for sync actions.
- Consider reusing existing dialog preview results when correctness can be preserved without stale plans.
