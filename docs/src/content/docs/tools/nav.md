# Nav Tool

Use Nav to browse depot and workspace paths and start file operations from the current selection.

## What You See

- Depot/workspace tree content for the active connection and workspace.
- Selection-aware context menus.
- File state refresh and workspace path resolution.
- Routes into sync, reconcile, checkout/add/delete, history, diff, bookmarks, Swarm, and file-open workflows.

## Common Tasks

- Browse a depot path or workspace path.
- Get Latest, Get Revision, remove from workspace, mark for add, or mark for delete.
- Reconcile offline work for selected local paths.
- Open History, Diff, Blame, or Show in Swarm for a selected file.
- Bookmark a selected file or folder.
- Open files in the configured editor or local explorer where path resolution succeeds.

## B4U vs P4V

P4V has mature Depot and Workspace tabs. B4U keeps navigation dense and routes selected paths into shared context-menu actions, sync/get-revision, reconcile, checkout/add/delete, History, Diff, Blame, Bookmarks, Swarm handoff, editor launch, and file explorer launch where workspace path resolution succeeds.

## Related Help

- [Context Menus](../features/context-menus.md)
- [Syncing](../features/syncing.md)
- [Bookmarks Tool](bookmarks.md)

## TODO

- Document the exact depot/workspace context-menu matrix as actions continue to converge through shared menu services.
- Add screenshots or short clips for depot browsing, workspace browsing, and path handoff once the visual layout stabilizes.
