# Reconcile Offline Work

**Status**: Active

## Overview

The reconcile flow scans a workspace-local scope for offline edits, adds, deletes, and move pairs, then lets the user review the results in a dedicated dialog before opening the selected items in Perforce.

The feature is launched from workspace-local selections, primarily from Nav context menus.

## User Flow

1. Open `Reconcile...` from a workspace-local selection.
2. The dialog loads a preview by running `p4 status` against the selected scope.
3. Review the results in the shared flat-file grid with the standard filter bar, paging, and bulk-selection actions.
4. Choose the target pending changelist through the shared changelist selector and configure reconcile options.
5. Confirm the selection to run the real `p4 reconcile`.

## Progress Model

Reconcile now uses two progress surfaces with different responsibilities:

- The reconcile dialog keeps a local loading overlay for preview and rescan work.
- The actual apply step runs through the shared progress queue used by sync and resolve.

### Why The Split Exists

The preview scan is required to render the dialog contents at all, so local in-dialog progress is the right fit there.

The apply step is a long-running cross-tool command after the user has already confirmed intent. That work now belongs to `ReconcileWorkflowService` and the shared progress queue rather than staying owned by the dialog view model.

### Preview Progress

Preview progress is driven by:

- `DialogService.ShowReconcileDialogAsync(...)`
- `ReconcileDialogViewModel`
- `PerforceServiceExtensions.StatusPreviewWithAccumulatorAsync(...)`
- `ReconcilePreviewProgressAccumulator`

Native `ClientProgress` callbacks are sampled on a timer before being marshalled to the UI thread, matching the sampled accumulator pattern used elsewhere in the app.

### Apply Progress

Apply progress is driven by:

- `ReconcileWorkflowService.RunReconcileWithProgressAsync(...)`
- `PerforceServiceExtensions.ReconcileWithAccumulatorAsync(...)`
- `ProgressQueueViewModel`

This means:

- the main window bottom bar shows the active reconcile summary
- the shared progress details dialog can inspect active reconcile work
- cancel flows route through the shared progress infrastructure when native progress is available

## Architecture

### Dialog Responsibilities

`ReconcileDialogViewModel` now owns:

- preview loading
- filtering through the shared flat-grid filter bar and row selection
- changelist selection through `PendingChangelistSelectorViewModel` and option capture
- returning a `ReconcileRequest`

It no longer executes the actual reconcile mutation directly.

### Command Coordination

`ReconcileWorkflowService` owns:

- executing the confirmed reconcile request
- publishing progress to the shared queue
- notifications after completion or failure
- refresh of Nav and Pending after a successful reconcile

## Native Progress Notes

The preview and apply paths both reuse Perforce native progress callback families for reconcile-style work:

- add/scan callbacks for directory discovery
- edit/reconcile callbacks for file checks
- match callbacks for move pairing

When totals are reported in file or item units, reconcile progress becomes determinate. If the environment falls back to the non-native path, progress remains high-level and indeterminate.

## Related Files

- `B4U/Views/Dialogs/ReconcileDialogView.axaml`
- `B4U/ViewModels/Dialogs/ReconcileDialogViewModel.cs`
- `B4U/Services/Workflows/ReconcileWorkflowService.cs`
- `B4U.Perforce/Extensions/PerforceServiceExtensions.Admin.cs`

## TODO

### Issues

- Closing the dialog should also cancel the reconcile scan occurring.
