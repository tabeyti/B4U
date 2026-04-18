# Nav Tool

**ViewModel:** `NavToolViewModel`  
**View:** `NavToolView.axaml`  
**Icon:** `mdi-file-tree`  
**Singleton:** Yes

Hierarchical browser for navigating both Perforce depot structure and local workspace files.

---

## Overview

The Nav tool provides a dual-mode tree view for browsing:
- **Depot Mode**: Perforce depot structure (`//depot/...`)
- **Workspace Mode**: Local workspace files mapped from the depot

Users can switch between modes, and the tool automatically syncs selection between views using `p4 where` to map depot paths to local paths and vice versa.

The global path bar can be focused from anywhere with `Alt+D`, which selects the current path text for quick replacement.
Typing in the path bar does not navigate immediately; the entered path is committed when the user presses `Enter`.
Committing a path brings Nav into view, switches to the matching depot or workspace tree, expands/selects the target item, and publishes the corresponding `ActiveFileRecord` so History refreshes against the typed target instead of the previously selected file.
Depot path-bar commits now suppress the Nav tool's `CurrentDepotPath` subscription while they update shared state, so the path bar performs a single explicit depot navigation instead of retriggering the same navigation through `AppState`.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `DepotRootItems` | `ObservableCollection<NavTreeItemViewModel>` | Root depot nodes |
| `DepotItemsSource` | `HierarchicalTreeDataGridSource` | Depot TreeDataGrid source |
| `WorkspaceRootItems` | `ObservableCollection<WorkspacesTreeItemViewModel>` | Workspace root nodes |
| `WorkspaceItemsSource` | `HierarchicalTreeDataGridSource` | Workspace TreeDataGrid source |
| `SelectedNavMode` | `NavViewMode` | Current mode (Depot or Workspace) |
| `WorkspaceRoot` | `string` | Local workspace root path from `ClientRoot` |
| `AppState` | `AppState` | Shared navigation/session context reference |

---

## Features

### Depot Tree
- Lazy-loading of directory contents via `p4 dirs` and `p4 fstat`
- File metadata display (type, size, modified date)
- Checkout status indicator (green checkmark for opened files)
- Out-of-date status indicator for files needing sync
- Path navigation via `AppState.CurrentDepotPath` subscription
- Expanded depot branches refresh in place without replacing already-realized nodes

### Workspace Tree
- Local file system browsing rooted at `ClientRoot`
- File metadata from local filesystem
- Perforce status indicators for workspace files:
  - Checked out
  - Needs resolve
  - Out of date
- Automatic sync with depot tree selection when switching modes
- Expanded workspace branches refresh in place without rebuilding the visible subtree
- Programmatic workspace selection now scrolls the selected row into view after expansion, including path-bar navigation and depot-to-workspace mode switching

### Cross-Mode Selection Sync
- Switching from Workspace to Depot: Uses `p4 where` to find depot path
- Switching from Depot to Workspace: Uses `p4 where` to find local path
- Automatic tree expansion and selection navigation
- Current depot/workspace selection is restored after nav refresh when the same path still exists

### Refresh Behavior
- Manual refresh reloads the active depot/workspace tree in place
- Bringing the Nav tool back into view triggers a refresh of the current mode
- Refresh preserves the currently selected path when it still exists after reload
- Expanded depot branches now refresh in bounded parallel waves instead of a single depth-first serial walk
- Post-sync status refresh now fans out bounded parallel `p4 fstat` requests for visible depot items, with a current cap of 4 concurrent requests
- Depot path-bar commits now avoid duplicate nav-to-path work by suppressing the `CurrentDepotPath`-driven depot navigation subscription during the explicit path-bar navigation flow
- This path is a useful manual verification point for native pool overlap because the Command Log should show several same-key `fstat` commands starting together after a multi-file sync

### Context Menu
- **Get Latest**: Sync file/folder to head revision
- **Get Revision...**: Open Get Revision dialog
- **Check Out**: Open file for edit (`p4 edit`)
- **Mark for Add**: Open selected local workspace files/directories for add via reconcile-add
- **Mark for Delete**: Open selected depot/workspace targets for delete (`p4 delete`)
- **Revert**: Revert opened files
- **Remove from Workspace**: Remove files from local workspace by syncing selected targets to revision `#0`
- **Add Bookmark**: Add file/folder to bookmarks
- **Reconcile...**: Scan the selected workspace/depot scope for offline edits, adds, deletes, and move pairs, then review everything in a single `FlatFileGridControl`-based dialog before applying
- **Show in Swarm**: Open file in Swarm file browser
- **Diff against latest revision**: Compare local vs head

Workspace view now exposes the same core navigation actions as depot view, using local-to-depot mapping when a Perforce path is required.

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| â†’ | AppState | Updates `CurrentDepotPath` and `ActiveFileRecord` on selection |
| â†’ | History | Triggers history view for selected file |
| â†’ | Diff | Triggers diff view for selected file |
| â†’ | CommandRelayManager | File operations (edit, revert, sync, etc.) |
| â† | AppState | Subscribes to `CurrentDepotPath` for external navigation requests |

---

## Data Flow

```
User selects item in tree
    â†’ OnDepotRowSelectionChanged / OnWorkspaceRowSelectionChanged
    â†’ AppState.ActiveFileRecord = selected item's FStatRecord
    â†’ AppState.CurrentDepotPath = selected path
    â†’ Other tools react to shared AppState context changes
```

---

## Key Methods

| Method | Description |
|--------|-------------|
| `Initialize()` | Loads both depot and workspace trees |
| `NavigateToPathAsync(path)` | Expands tree to reach specified depot path |
| `NavigateToWorkspacePathAsync(path)` | Expands tree to reach specified local path |
| `RefreshFileStatusesAsync(files)` | Updates out-of-date/checkout status after sync |

---

## TODO / Planning

### Incomplete Features
1. **Show in History for folders**: Context menu option Show in History should also be enabled for folders. It may seem redundant as history updates with these clicks anyways, but if the history view isn't visible, doing this action should bring it into visibility which helps with navigating.
2. **Not in Workspace Status**: When certain files aren't in the workspace, these should be marked somehow. Or maybe we should only mark those that are in workspace? Not sure which is more performant/better.
3. Open for folders does nothing, but it should open the user's file manager/explorer to that folder

### Issues
- Opening file just shows a blank file. don't see any p4 print either happening in command window.
- ~~Selecting a file in the depot view and then switching to the workspace view, we don't see that same file selected/navigated to. Folders though are selected, but not navigated/scrolled to either.~~ **DONE**
  - `NavToolView` now hooks workspace row selection the same way it already handled depot row selection.
  - A delayed post-mode-switch scroll pass also runs when `SelectedNavMode` changes, so selections made during workspace expansion become visible once the workspace tree is realized.
- We are always scrolling/navigating to the selected item on any refresh. This should only occur on specific instances:
  - Workspace View selection to Depot View switch
  - Path bar updates
  - User is using the Navigator (IsSelected)
- When we submit something in pending or change the state of a file, we don't see that state updated in nav. For instance, I checkout a file in nav and it shows check mark. I go to pending and submit that file. File stills shows as checked out in nav workspace view.

### Future Enhancements
- Multi-select support. Considerations include context menu options for groups, etc.
- Drag/drop from Nav tree items into PendingView components:
  - Drop on PendingChangelistItem: Add file to that CL
  - Drop on OpenedFilesGrid: Add file to associated CL
- Arrow key navigation: up/down traversal, right for expanding row, left for collapsing
