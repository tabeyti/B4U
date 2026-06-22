# Workspaces Tool

Workspaces lists Perforce clients, lets you inspect workspace specs, and supports switching the active workspace without leaving B4U.

## When To Use It

- Confirm which workspace is currently active.
- Switch to another workspace on the same server.
- Inspect workspace details before syncing, editing, or submitting.

## Open The Tool

- Open `Workspaces` from the tool sidebar.
- Open from user/navigation workflows when workspace context is relevant.
- Use tool context actions for details, create/edit, and switch behavior.

## What You See

| Area | Purpose |
|------|---------|
| Workspaces grid | Client name, owner, host, root, and access/update metadata |
| Current indicator | Shows which workspace is active right now |
| Header workspace switcher | Lists switchable workspaces from Perforce clients on the active server |
| Owner filter | Narrow list by workspace owner |
| Paging controls | Navigate large workspace result sets |

## Common Tasks

### Switch Active Workspace

1. Select a target workspace.
2. Run `Switch To Workspace`.
3. Confirm the current-workspace indicator and continue work.

The header client drop-down also switches workspaces. It is populated from Perforce clients, not only saved B4U connection entries.

### Inspect Workspace Details

1. Select a workspace row.
2. Open details.
3. Review mappings and metadata before operations.

### Focus On Another User's Workspaces

1. Enter an owner in the filter.
2. Refresh the list.
3. Inspect only that owner's clients.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Workspace/client management views | Dedicated Workspaces tool | Docked workflow with direct cross-tool continuity |
| Switch workspace then manually recover context | Workspace switch updates app-wide context | Better continuity across Pending/Nav/History/Search |
| Separate dialogs and panes | Single tool with details and actions | Faster day-to-day workspace operations |

## Tips

- Verify workspace root and owner before switching.
- Keep Workspaces visible when working across multiple clients.
- Refresh after creating or editing specs to validate server state.

## Limitations

- Workspace switching is restricted to compatible server context.
- Large workspace sets may require filtering for practical use.
- Some advanced workspace admin tasks may still be easier in P4V or CLI.

## Related Help

- [Workspace Browser](../features/workspace-browser.md)
- [Pending Tool](pending.md)
- [Nav Tool](nav.md)
