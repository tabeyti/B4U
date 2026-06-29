# Command Log Tool

Use Command Log when you need to see exactly what B4U sent to Perforce or Swarm and what came back.

## Modes

- Perforce: individual Perforce command entries with status, command text, connection, duration, output, warnings, and errors.
- Groups: command batches grouped by workflow operation so multi-step actions can be inspected as one unit.
- Swarm: HTTP/API requests made by the Swarm and Code Review services, including URL/server, status, duration, and response details.

## Common Tasks

- Filter command history by text, connection, status, command, or output.
- Select a row to view the full detail text.
- Cancel a running command when the underlying command supports cancellation.
- Copy command text, connection/server, duration, or grouped command details.
- Keep the log docked beside Pending, Diff, Resolve, Sync, or Code Review while testing a workflow.

## B4U vs P4V

P4V has mature logging and activity monitor surfaces. B4U's difference is the combined Perforce plus Swarm diagnostic view, grouped workflow entries, and copy-ready detail output inside the same dock layout as the active tool.

## Related Help

- [Troubleshooting Logs](../troubleshooting/logs.md)
- [Troubleshooting Commands](../workflows/troubleshooting.md)
- [Swarm Integration](../features/swarm.md)

## TODO

- Document which command transports support cancellation and which only record completion.
- Add examples of grouped workflow entries for sync, submit, reconcile, resolve, and Swarm review flows.
