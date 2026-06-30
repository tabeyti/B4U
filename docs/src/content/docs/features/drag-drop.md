# Drag and Drop Feature

**Status**: Implemented

## Overview

B4U provides drag-drop functionality for moving files between changelists and assigning changelists to groups. The system uses centralized target registration with per-control visual behaviors for consistent feedback.

---

## Architecture

### Components

| Component | Purpose |
|-----------|---------|
| `IDragDropService` | Central coordination interface |
| `DragDropService` | Implementation with drop zone management |
| `IDropTargetVisualBehavior` | Visual feedback contract for registered targets |
| `DropTargetBehavior` | Attached behavior for ordinary drop targets |
| `ListBoxDragSourceBehavior` | Drag source and optional list-level drop target for ListBox items |
| `TreeDataGridDragBehavior` | Drag source for TreeDataGrid rows |

## Supported Operations

### File Operations

| Source | Target | Operation |
|--------|--------|-----------|
| OpenedFilesGrid | PendingChangelist | Move files to CL |
| OpenedFilesGrid | ChangeGroup | Move files to group's CL |
| ShelvedFilesGrid | PendingChangelist | Unshelve to CL |

### Changelist Operations

| Source | Target | Operation |
|--------|--------|-----------|
| PendingChangelist | ChangeGroup | Assign CL to group |
| PendingChangelist | PendingChangelist | Merge CLs (future) |

---

## Visual Feedback

### Drop Zone Indicators

- **Normal state**: Light blue background with border
- **Hover state**: Darker background (2.5x opacity), thicker border (3px)
- **Invalid target**: No indicator shown

### Drag Preview

- Semi-transparent copy of dragged item(s)
- Follows cursor during drag
- Shows count badge for multi-select

---

## Centralized Adorner Management

The system uses centralized drop zone control to prevent conflicts:

1. **Drag starts**: `DragDropService.UpdateDropZoneVisibility(sourceId, items, true)`
2. **Service notifies**: Registered target visual behaviors
3. **Valid targets**: Show drop zone adorner
4. **Hover detection**: `HighlightDropTarget(targetId, true)` enhances visual
5. **Drag ends**: `UpdateDropZoneVisibility(sourceId, items, false)` cleans up

### Pending Changelist List

The Pending changelist browser registers the `ListBox` as a single drop target for file rows instead of attaching a `DropTargetBehavior` to every changelist row. During a drag from opened or shelved file grids, `TreeDataGridDragBehavior` asks the list target to resolve the row under the pointer, and that row's `ChangelistBrowserEntry` becomes the operation target.

This keeps file-to-changelist drops row-specific while avoiding per-pointer scans across every materialized changelist row and avoiding large adorner churn at drag start.

---

## TODO / Planning

### Issues
- Sometimes in the PendingView when dragging then dropping a changelistitem into a group, that item persists after drop for a few seconds.

### Incomplete Features
1. **Nav tree drag to Pending**: Add drag/drop from Nav tree items into PendingView components
   - Drop on PendingChangelistItem: Add file to that CL
   - Drop on OpenedFilesGrid: Add file to associated CL

### Future Enhancements
- Drag files from external file explorer
- Drag to create new changelist
- Cross-tool drag (e.g., History to Diff)
- Keyboard modifiers for copy vs move
