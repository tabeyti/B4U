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

## Commands That Appear Stuck

If a command appears to hang after switching workspaces, open [Command Log](../tools/command-log.md) and check whether the running entry belongs to the workspace switch group or a follow-up refresh group. Pending status refreshes can issue bounded `p4 fstat -m1 ...` probes for each visible changelist.

B4U closes CLI stdin for commands that do not intentionally provide input, so a fallback `p4` process should fail instead of waiting forever at an unseen password prompt. Native commands route authentication prompts through the B4U login flow and support command-log cancellation where the underlying Perforce API can cancel the request.

## Workspace Mismatch Checks

- Confirm file paths are mapped in the active workspace.
- Switch workspace in [Workspaces](../tools/workspaces.md) if needed.
- Refresh Nav/Pending after workspace changes.

## Related Help

- [Workspaces Tool](../tools/workspaces.md)
- [Authentication](../features/authentication.md)
- [Command Log](../tools/command-log.md)
