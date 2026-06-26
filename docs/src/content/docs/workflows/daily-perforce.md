# Daily Perforce Workflow

This is the default day-to-day path for browsing files, syncing, making changes, and submitting work in B4U.

## Typical Flow

1. Confirm your connection and workspace.
2. Browse files in Nav.
3. Sync to latest if needed.
4. Open files for edit/add/delete.
5. Manage pending files and changelists.
6. Diff and verify your changes.
7. Submit.

## Step-by-Step

1. Open [Nav](../tools/nav.md) and confirm you are in the expected depot/workspace path.
2. Use [Workspaces](../tools/workspaces.md) if you need to switch clients.
3. Sync target paths using your normal sync entry point.
4. Open files for edit/add/delete from context menus.
5. Review pending changes in [Pending](../tools/pending.md).
6. Validate edits in [Diff](../tools/diff.md).
7. Submit through the pending workflow.

## Validation and Recovery

- Use [Command Log](../tools/command-log.md) to confirm command outcomes.
- If file states look stale, refresh relevant tools.
- If submit fails, inspect warnings/errors and retry after resolving blockers.

## Related Help

- [Core Concepts](../core-concepts.md)
- [Syncing](../features/syncing.md)
- [Troubleshooting](../troubleshooting/README.md)
