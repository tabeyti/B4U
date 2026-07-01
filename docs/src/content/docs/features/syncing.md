# Syncing

Syncing updates the active workspace from the depot. B4U routes UI sync requests through `SyncWorkflowService` so context menus, dialogs, progress reporting, cancellation, refresh behavior, and diagnostics stay consistent.

## Current Capabilities

- Get Latest from supported Nav, History, Change Details, and Pending contexts.
- Get Revision dialog for revision-number, changelist-number, force, safe-update, and preview-style workflows.
- Get Revision preview results use the shared flat file grid with text filtering and pagination.
- Preview-first sync planning for UI sync flows before the real sync runs.
- Progress queue integration with scanning, delete, and transfer phases.
- Native Perforce progress callbacks through the `B4U.Perforce` native bridge.
- Cancellation for active native sync requests.
- Post-sync refresh plans for affected tools and visible file status.
- Command Log visibility for preview, sync, and diagnostic output.

## Preview-First Flow

B4U runs a sync preview before live UI sync operations. The preview provides stable file and byte totals before native transfer callbacks start.

High-level flow:

1. Start a progress item in scanning mode.
2. Run `p4 sync -n` with the same effective paths, revision, and options as the requested real sync.
3. Summarize preview results into total affected files, transfer files, delete files, and transfer bytes.
4. Skip the live sync when the preview is empty.
5. Seed the live progress accumulator with preview totals.
6. Run the real sync and use native callbacks for phase, current file, completion, transfer, and cancellation updates.
7. Refresh affected tools after completion.

Preview totals are treated as authoritative operation totals. Native callbacks remain important for activity and phase changes, but per-file callback totals do not replace the preview plan.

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

The sync progress model combines preview planning, native callbacks, and UI sampling:

- `SyncPreviewSummary` stores preview-derived totals and records.
- `SyncProgressAccumulator` stores thread-safe latest progress state.
- Native callbacks update the accumulator from worker threads.
- `SyncWorkflowService` samples progress on a timer and posts UI updates to the progress queue.
- Delete counts and transfer counts are tracked separately so delete-heavy syncs do not look stuck.
- Zero-progress snapshots are valid and do not fault the UI.

## Architecture

| Component | Responsibility |
|-----------|----------------|
| `PerforceServiceExtensions.Sync` | Preview, live sync, action classification, and native progress consumption. |
| `SyncRecord` | Parsed per-file sync output. |
| `SyncPreviewSummary` | Preview totals and records. |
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
- Document exact context-menu availability once the context-menu docs are generated from the same source as the menus.
