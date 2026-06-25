# Pending Tool

Pending is the primary tool for managing work in progress: changelists, opened files, shelved files, and review-related actions.

## When To Use It

- Create and manage pending changelists.
- Move files, shelve work, and prepare submits.
- Check unresolved files and open related resolve or review actions.

## Open The Tool

- Open `Pending` from the right-hand tool sidebar.
- It is usually in default layouts for daily Perforce work.
- Some actions in other tools route you back to Pending automatically.

## What You See

| Area | Purpose |
|------|---------|
| Changelist list | Pending changelists, optional grouping, and status indicators |
| Details panel | Selected changelist description and file panes |
| Opened files grid | Files currently opened in the selected changelist |
| Shelved files grid | Files shelved in the selected changelist |

## Common Tasks

### Create And Organize Changelists

1. Open the changelist context menu.
2. Create a new changelist and edit its description.
3. Move or drag files into the correct changelist.

### Shelve Work

1. Select a changelist with opened files.
2. Use `Shelve` actions from changelist or file context menus.
3. Confirm shelved files appear in the shelved grid.

### Prepare For Submit

1. Review opened files and unresolved indicators.
2. Diff important files before submit.
3. Run resolve or revert actions as needed, then submit.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Pending tab | Pending tool | Similar purpose with dockable layout integration |
| Changelist grouping/favorites patterns | Built-in changelist groups | B4U supports persistent grouping inside the tool |
| Shelve/unshelve actions | Opened/shelved grids and context menus | Faster side-by-side file management |

## Tips

- Keep descriptions clear; they are reused in reviews and history.
- Use groupings to separate feature work, fixes, and experiments.
- Enable tool preference persistence from the Pending tool chrome to restore changelist filters and opened/shelved grid filter choices across sessions.
- If switching between users, verify actions are still enabled before editing.

## Limitations

- Viewing another user's pending work is read-limited for safety.
- Some actions are disabled when required file/changelist state is missing.
- Very large changelists can take longer to refresh.

## Related Help

- [Resolve Tool](resolve.md)
- [Diff Tool](diff.md)
- [Submit](../features/submit.md)
