# Syncing

Syncing updates the active workspace from the depot. B4U provides consistent progress, cancellation, notifications, diagnostics, and post-sync refresh behavior across supported entry points.

## Entry Points

| Source | Typical Actions |
| --- | --- |
| Nav | Get Latest, Get Revision, remove from workspace |
| History | Sync to a selected revision or changelist |
| Change Details | Get a submitted file revision |
| Pending | Get Latest or Get Revision for supported opened-file contexts |
| Labels | Sync workspace content to a selected label |

## Get Revision

The Get Revision dialog supports changelist and file-revision targets, force sync, safe update, and preview. Preview shows the planned results without modifying the workspace. Label sync uses its dedicated Labels workflow.

Live sync starts immediately and reports scanning, deletion, file-transfer, and byte-transfer activity through the shared progress queue. Active native operations can be cancelled. After completion, B4U refreshes affected tool and file state and records command details in Command Log.

The bottom status bar shows the most recent successful sync for the active workspace, including its resolved changelist and requested path. Switching connections or workspaces clears the status so information from another workspace is never shown.
