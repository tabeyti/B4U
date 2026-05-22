# Nav Tool

Nav is the main browser for depot and workspace paths. Use it to move through files and folders, then drive other tools like History, Diff, and Pending from your current selection.

## When To Use It

- Browse depot folders and files.
- Browse local workspace files mapped to Perforce.
- Set the active file/folder context for other tools.

## Open The Tool

- Open `Nav` from the right-hand tool sidebar.
- It is commonly part of default layouts.
- You can navigate directly by typing a path in the path bar.

## What You See

| Area | Purpose |
|------|---------|
| Mode selector | Switch between Depot and Workspace trees |
| Path bar | Enter depot (`//...`) or local workspace paths |
| Tree grid | Browse folders/files and inspect status indicators |
| Context menu | Run file/folder actions such as sync, edit, revert, diff, and bookmarks |

## Common Tasks

### Browse A Depot Path

1. Switch to Depot mode.
2. Expand folders or type a depot path in the path bar.
3. Select a file or folder to update tool context.

### Browse A Workspace Path

1. Switch to Workspace mode.
2. Navigate local folders under your client root.
3. Select a file to drive history/diff/pending flows.

### Run File Operations From Nav

1. Right-click a file or folder.
2. Choose actions such as `Get Latest`, `Check Out`, `Revert`, or `Diff against latest revision`.
3. Confirm the operation and refresh if needed.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Depot/workspace tree panes | Single Nav tool with mode switch | One tool handles both views |
| Address/path entry patterns | Path bar with direct commit on Enter | Fast direct navigation |
| Context operations in tree | Context operations in Nav tree | Similar workflow with B4U cross-tool updates |

## Tips

- Use the path bar when you already know the target path.
- If a path maps between depot and workspace, switching mode keeps navigation aligned.
- When in doubt after heavy operations, use refresh in Nav.

## Limitations

- Some large trees may require additional loading time.
- Multi-select workflows in Nav are limited compared to list/grid tools.
- Availability of actions depends on file type, mapping, and workspace state.

## Related Help

- [Pending Tool](pending.md)
- [History Tool](history.md)
- [Bookmarks Tool](bookmarks.md)
