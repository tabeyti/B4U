# Reconcile Offline Work

Reconcile detects workspace changes made outside Perforce, including edits, additions, deletions, and move pairs, before opening the selected files in a pending changelist.

## Workflow

1. Select a workspace-local path in Nav and choose **Reconcile...**.
2. Wait for the preview scan to complete.
3. Filter and select the detected files.
4. Select or create the target pending changelist and configure the reconcile options.
5. Confirm to apply the selected changes.

Preview and rescan progress stays inside the dialog. After confirmation, apply progress appears in the shared progress queue, where supported operations can be inspected or cancelled. A successful reconcile refreshes Nav and Pending.

## Known Limitations

Closing the dialog does not currently cancel a preview scan already in progress.
