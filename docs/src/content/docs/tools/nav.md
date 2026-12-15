# Nav Tool

Use Nav to browse depot and workspace paths and start file operations from the current selection.

## What You See

- Use the underlined mode to identify which tree you are browsing. Choose **Depot** or **Workspace** to switch trees.
- Selection-aware context menus.
- File state refresh and workspace path resolution.
- Routes into sync, reconcile, checkout/add/delete, history, diff, bookmarks, Swarm, and file-open workflows.

## Common Tasks

- Browse a depot path or workspace path.
- Press `Alt+D` or click the **Alt+D** button to select the current path. Enter a depot or local path. Typed text is completed automatically. Press `Ctrl+Space` to show every path available at the current location. Moving through that list only changes the highlighted item—press `Enter` to accept it.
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
