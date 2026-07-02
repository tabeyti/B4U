# Workspaces Tool

Use Workspaces to inspect clients and switch the active workspace for the current connection.

## What You See

- Workspace/client list with filtering and paging.
- Owner-focused browsing, including handoff from Users.
- Current workspace indicator.
- Workspace details for the selected client.
- Active workspace switching through the connection/session coordination path.

## Common Tasks

- Find a workspace by name, owner, host, root, or stream.
- Switch the active workspace.
- Inspect workspace details before switching.
- Focus the list on a selected user from the Users tool.
- Return to the current user's workspace list after investigating another owner.

## B4U vs P4V

P4V has mature workspace management and client-spec editing. B4U covers the daily browse/filter/detail/switch workflow, owner-focused browsing from Users, current workspace marking, active session switching, and context links to Pending, Nav, Streams, and the active connection header.

## Related Help

- [Users Tool](users.md)
- [Streams Tool](streams.md)
- [Perforce Connection Issues](../troubleshooting/perforce-connection.md)

## TODO

- Document which workspace spec edits are intentionally supported in B4U versus left to P4V.
- Add details for stream workspace switching once the settings page is finalized.
