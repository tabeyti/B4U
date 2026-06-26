# Perforce Connection Issues

Use this page for login failures, workspace mismatch, trust issues, or command authorization errors.

## Common Signs

- Authentication errors or expired session behavior.
- Commands targeting the wrong client/workspace.
- Connection appears valid but command permissions fail.

## Recovery Steps

1. Verify server/port, user, and active workspace/client.
2. Re-authenticate using the configured B4U auth flow.
3. Confirm ticket/trust prerequisites on the machine.
4. Retry a small command (for example, simple file listing) to validate session.
5. Re-run the original workflow.

## Workspace Mismatch Checks

- Confirm file paths are mapped in the active workspace.
- Switch workspace in [Workspaces](../tools/workspaces.md) if needed.
- Refresh Nav/Pending after workspace changes.

## Related Help

- [Workspaces Tool](../tools/workspaces.md)
- [Authentication](../features/authentication.md)
- [Command Log](../tools/command-log.md)
