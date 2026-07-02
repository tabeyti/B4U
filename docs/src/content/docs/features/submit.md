# Submit

Submit sends a numbered pending changelist to Perforce from the Pending tool.

## Entry Point

- Open the Pending tool.
- Right-click a pending changelist row.
- Choose **Submit...**.

The menu item is enabled only for one selected numbered changelist that has opened files and is not already marked unresolved or out of date in the pending list.

## Safety Policy

The first implementation intentionally supports numbered changelists only.

Submit is blocked when:

- no changelist is selected
- the selected changelist is `default` or `0`
- the Pending tool is viewing another user's changes
- the changelist has no opened files
- the changelist has unresolved files
- the changelist has out-of-date files

`SubmitWorkflowService` repeats the important Perforce-backed checks immediately before submit. This keeps the context-menu state useful for UX without trusting stale UI state for the destructive operation.

## Confirmation

Before Perforce is called, B4U shows a custom submit confirmation dialog with:

- changelist number
- workspace
- opened file count
- changelist description
- an explicit warning that submit is not a local operation

Canceling the dialog does not run any Perforce command.

When the submit override is configured for conditional continuation, this confirmation still appears before the external tool runs. If the tool exits with a non-zero code, B4U does not call Perforce submit.

## Execution

`SubmitWorkflowService.SubmitPendingChangeAsync(...)` owns submit orchestration.

The Perforce layer runs:

```text
p4 submit -c <change>
```

through the native API progress path, not by shelling out. Progress callbacks are accumulated in `SubmitProgressAccumulator` and sampled by the existing `ProgressQueueViewModel` UI, matching the sync and reconcile progress pattern.
The accumulator is seeded with the opened-file count from the pending changelist before submit starts, then native transfer callbacks update the completed count and byte progress. Lower per-file callback totals are treated as partial observations so the title continues to show progress against the overall changelist file count.

The submit operation is cancellable through the existing progress cancel button. Cancellation requests use the native request cancellation path.

If an external submit override is configured to replace native submit, B4U runs the external tool instead of the native submit operation. If it is configured to run before submit, B4U waits asynchronously for the tool result and queues native submit only when the tool exits successfully.

## Options

V1 does not expose advanced `p4 submit -f submitoption` choices. Workspace `SubmitOptions` are respected by Perforce as configured on the client.

## Refresh Behavior

On success, B4U refreshes:

- Pending list state for the submitted changelist
- opened and shelved grids for the submitted changelist
- navigator file status for files that were submitted
- open diffs for submitted files, by invalidating stale diff state

On failure or cancellation, B4U refreshes the pending changelist and grids because Perforce can leave files open, locked, or otherwise changed after a failed submit attempt.

## Testing

Submit has unit coverage for:

- native submit progress mapping
- submit progress accumulation
- submit output parsing
- Pending context-menu submit enablement policy

Functional validation should be run against a seeded Perforce workspace before broad use, especially for progress/cancellation behavior and failed-submit cleanup.
