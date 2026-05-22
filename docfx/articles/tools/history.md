# History Tool

History shows submitted changelist history for folders and revision history for files. It helps you answer what changed, who changed it, and when.

## When To Use It

- Review submitted changelists for a depot path.
- Inspect revision history for a specific file.
- Open Change Details or Diff from historical results.

## Open The Tool

- Open `History` from the right-hand tool sidebar.
- Selecting paths in Nav can update History automatically.
- Other tools can send history context into this tool.

## What You See

| Area | Purpose |
|------|---------|
| Mode area | Changelist mode for folders, file-history mode for files |
| History grid | Submitted results with user/date/description |
| Filters | Description/user filters and max-result controls |
| Context menu | Open change details, copy changelist, run diff/sync actions |

## Common Tasks

### Review Folder-Level Submitted History

1. Select a depot folder in Nav.
2. Confirm History is in changelist mode.
3. Filter by user or description to narrow results.

### Inspect A File's Revision Timeline

1. Select a specific file in Nav.
2. Review revisions in file-history mode.
3. Open change details or diff against previous revision.

### Open A Submitted Changelist

1. Select a changelist row.
2. Use `Open Change Details`.
3. Continue investigation in the Change Details tool.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Folder/file history views | One History tool with mode switching | Context-driven switching in a docked tool |
| Open details/diff from history | Same via context menu and double-click | Similar workflow with tighter cross-tool routing |
| Result limit controls | Built-in max results and filters | Easy bounded history queries |

## Tips

- Start from Nav selection to avoid searching broad depot scopes.
- Use user filters for noisy repositories.
- Keep result limits practical when working on large paths.

## Limitations

- Extremely large history ranges can be slow.
- Displayed results depend on current connection/workspace context.
- Some actions are mode-specific (folder history vs file history).

## Related Help

- [Nav Tool](nav.md)
- [Change Details Tool](change-details.md)
- [Diff Tool](diff.md)
