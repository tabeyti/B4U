# Bookmarks Tool

Bookmarks gives you a fast way to return to important files, folders, and changelists without re-browsing depot paths.

## When To Use It

- Keep a working set of frequently used files or folders.
- Save important submitted changelists for follow-up.
- Jump back into active investigation paths quickly.

## Open The Tool

- Open `Bookmarks` from the tool sidebar.
- Add bookmarks from supported file and changelist context menus in other tools.
- Double-click a bookmark row to open it.

## What You See

| Area | Purpose |
|------|---------|
| Bookmark grid | Connection-scoped list of saved bookmarks |
| Filter box | Filter by name, path, or description |
| Type column | Distinguishes file, folder, and changelist bookmarks |
| Context menu | Open, show in Nav, copy path, and delete actions |

## Common Tasks

### Open A Saved Bookmark

1. Open Bookmarks.
2. Filter or select the target row.
3. Open it to jump to file, folder, or changelist context.

### Show A Bookmark In Nav

1. Select a file or folder bookmark.
2. Run `Show In Nav`.
3. Continue work from [Nav](nav.md) with that path selected.

### Clean Up Old Bookmarks

1. Filter for stale or irrelevant items.
2. Delete selected bookmarks.
3. Keep only current working-set entries.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Favorites and location shortcuts | Dedicated Bookmarks tool | Centralized list with filtering and cross-tool actions |
| Path-focused shortcuts | File/folder/changelist bookmark types | One place for navigation and change follow-up |
| More static nav-driven usage | Dockable tool with context actions | Faster pivot between investigation and execution tools |

## Tips

- Keep bookmark names explicit so filters stay useful.
- Use changelist bookmarks for release or incident tracking work.
- Treat bookmarks as connection-specific working memory, not a permanent archive.

## Limitations

- Bookmarks are scoped to the active connection context.
- `Show In Nav` does not apply to changelist-type bookmarks.
- Some “show in pending” style flows are not fully implemented yet.

## Related Help

- [Nav Tool](nav.md)
- [Change Details Tool](change-details.md)
- [History Tool](history.md)
