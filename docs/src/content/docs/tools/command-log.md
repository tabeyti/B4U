# Command Log Tool

Use Command Log when you need to see exactly what B4U sent to Perforce or Swarm and what came back.

## Modes

- Perforce: individual Perforce command entries with status, command text, connection, duration, output, warnings, and errors.
- Groups: command batches grouped by workflow operation so multi-step actions can be inspected as one unit.
- Swarm: HTTP/API requests made by the Swarm and Code Review services, including URL/server, status, duration, and response details.

## Grouped Workflows

The Groups mode is intended for user actions that can issue more than one Perforce command. Current grouped workflows include workspace switching, workspace refresh, visible-tool refresh, refresh-plan application, pending changelist detail refresh, submit, sync/get latest, reconcile offline work, mark for add/delete, Time-lapse load, description updates, and pending file operations such as shelve, unshelve, revert, reopen, checkout, delete shelves, and delete changelists.

## Common Tasks

- Filter command history by text, connection, status, command, or output.
- Select a row to view the full detail text.
- Cancel a running command when the underlying command supports cancellation.
- Copy command text, connection/server, duration, or grouped command details.
- Keep the log docked beside Pending, Diff, Resolve, Sync, or Code Review while testing a workflow.
- Use the active-command indicator in the main window to open the log with the oldest in-flight command selected.

## B4U vs P4V

P4V has mature logging and activity monitor surfaces. B4U's difference is the combined Perforce plus Swarm diagnostic view, grouped multi-command operation entries, active command counts, cancellation where supported, filters, and copy-ready detail output inside the same dock layout as the active tool.

## Related Help

- [Troubleshooting Logs](../troubleshooting/logs.md)
- [Swarm Integration](../features/swarm.md)
