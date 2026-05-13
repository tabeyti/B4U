# Pending Tool

**ViewModel:** `PendingViewModel`
**View:** `PendingView.axaml`
**Icon:** `mdi-source-branch`
**Singleton:** Yes

Manages pending changelists with grouping, opened files, shelved files, and Swarm integration.

---

## Overview

The Pending tool is the primary interface for managing work in progress. It displays:
- Pending changelists (grouped and ungrouped)
- Opened files in the selected changelist
- Shelved files in the selected changelist
- Swarm review status integration

---

## Sub-ViewModels

| ViewModel | Purpose |
|-----------|---------|
| `PendingChangeViewModel` | Individual changelist representation |
| `ChangeGroupsViewModel` | User-defined CL groupings |
| `ChangeGroupItemViewModel` | Single group in the groups list |
| `PendingChangeDetailsViewModel` | Right-side details panel |
| `OpenedFilesGridViewModel` | Grid of opened files in selected CL |
| `ShelvedFilesGridViewModel` | Grid of shelved files in selected CL |

The opened and shelved file panes now share a reusable flat file-grid shell:
- `B4U/Controls/FlatFileGridControl.axaml`
- `B4U/ViewModels/FlatFileGridViewModelBase<T>`

The pending-specific grid view models still own their row types, columns, selection reconciliation, and command behavior, but filtering, pagination, header chrome, and common TreeDataGrid behavior are centralized in the shared control/base pair.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `PendingChanges` | `ObservableCollection<PendingChangeViewModel>` | All pending CLs |
| `UnifiedPendingList` | `ObservableCollection<IPendingListItem>` | Groups + ungrouped CLs |
| `SelectedChange` | `PendingChangeViewModel?` | Currently selected CL |
| `SelectedListItem` | `IPendingListItem?` | Selected item in unified list |
| `ChangeGroups` | `ChangeGroupsViewModel` | Group management |
| `DetailsPanel` | `PendingChangeDetailsViewModel` | Right-side details |
| `SortMode` | `PendingSortMode` | Alphabetical, ByDateAsc, ByDateDesc |
| `DescriptionFilter` | `string` | Filter CLs by description |
| `SelectedUser` | `string` | User whose pending changes are displayed |
| `IsViewingOtherUser` | `bool` | True when viewing another user's changes |
| `FilterByCurrentWorkspace` | `bool` | Filter to current workspace only |
| `UserSuggestions` | `ObservableCollection<string>` | Autocomplete suggestions |

---

## Changelist Status Indicators

| Property | Icon | Meaning |
|----------|------|---------|
| `HasOpened` | - | CL has opened files |
| `HasShelved` | `mdi-package-variant` | CL has shelved files |
| `HasUnresolved` | `mdi-help-rhombus-outline` | CL has files needing resolve |
| `HasSwarmReview` | Swarm icons | CL has associated Swarm review |

---

## Features

### Layout Modes
- Split mode shows changelists and selected changelist details side by side for the existing wide drag-drop workflow.
- Changelists mode hides the details pane and lets the changelist list use the full tool width for narrower dock layouts.
- Details mode hides the changelist list and lets opened/shelved file details use the full tool width after a changelist is selected.
- The mode switch is local visual state only; it does not duplicate pending data, reload Perforce state, or change changelist/file selection behavior.

### User Switching
- View pending changes for any user via autocomplete selector
- Default shows current user's changes
- When viewing another user:
  - Opened files grid hidden
  - Most actions disabled
  - Only Swarm actions (Show Code Review) remain available

### Changelist Groups
- Create, rename, delete groups
- Drag-drop CLs into groups
- Groups persist in UserSettings
- Expansion state preserved across refreshes
- Group headers act as expand/collapse rows, not selectable changelist rows
- Optional flat-list mode hides group headers and shows all changelists in one list without changing saved group membership

### Changelist Operations
- Create new changelist
- Delete changelist
- Edit description (with markdown preview toggle); description edits update the pending save buffer immediately, and the details header row can be resized for long descriptions
- Revert all files / Revert unchanged files
- Shelve all files / Delete all shelved files
- Provide the shared pending-changelist picker data source used by dialogs and file-operation target selection outside the tool

### Swarm Integration
- Review status display (icons for pending, approved, etc.)
- Show Code Review (opens in browser)
- Create Review (two-step wizard dialog)

### Drag-Drop
- Drag files between CLs
- Drag CLs into groups
- Drag opened files into the selected changelist's shelved grid to shelve them directly without prompting for a target changelist
- Drag shelved files back into the opened grid to unshelve from the shelf's owning changelist
- Drop zone highlighting with hover feedback

### Refresh Behavior
- Manual refresh and auto-refresh are passive and non-blocking
- When the Pending tool becomes visible again after being hidden, it performs a passive refresh
- Existing changelist rows and file rows are updated in place when possible
- The opened and shelved details grids reconcile the current page in place to avoid clear/re-add visual blips during refresh
- Opened and shelved file-grid selection is preserved by stable file identity across refresh, for both single-select and multi-select
- When the same changelist is refreshed, the details panel snapshots file-grid selection before clearing transient rows and restores it after the new file content arrives
- If the selected changelist or file disappears during refresh, selection is cleared
- On changelist switch, the details panel clears the previous opened/shelved rows immediately to avoid showing stale files from the last selection
- The right-hand details header shows a lightweight indeterminate loading indicator while the next changelist's file lists are loading
- Selecting the default changelist expands the opened files grid to fill the full details area because shelved files and the description panel do not apply there
- Shared filter/pagination chrome is provided by `FlatFileGridControl`; pending grids opt into drag/drop and filename-only display on top of that shared shell

---

## Context Menu Actions

### Changelist Context Menu
- New Changelist
- Delete Changelist
- Revert All Files
- Revert Unchanged Files
- Shelve All Files
- Delete All Shelved Files
- Resolve... (if has unresolved)
- Create Review / Show Code Review
- Add to Group / Remove from Group

### Opened Files Context Menu
- Diff Against Have
  Diffs the opened local workspace file against the current `have` revision
- Diff Against Shelved
- Diff Against Latest Revision
  Compares the current workspace file against `#head`, not depot `have` vs `head`
- Revert
- Shelve
- Move to Changelist...
- Resolve... (if unresolved)

### Shelved Files Context Menu
- Diff Against Workspace File
- Diff Against Source Revision
  Compares the shelved file against the source/base revision it was created from, including `#1`
- Unshelve
- Delete Shelved File

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| -> | DetailsPanel | Populates grids on CL selection |
| -> | Diff | File selection triggers diff display |
| -> | Workflow services | File operations route through focused workflow services |
| -> | UserSettings | Group persistence |
| -> | SwarmService | Review status and creation |
| <- | IUserCacheService | User suggestions for autocomplete |

---

## TODO / Planning

### Future Future Enhancements
- Group ordering/pinning/color customization

### Future Enhancements
- Add "Submit" button to the changelist details header.
- Multi-selection for moving CLs between groups.
- Context Menu:
  - Move to... - opens the pending cl control for moving cl to or creating a new one

### Maintenance Notes
- Removed obsolete pending-list debug traces, no-op browser-item commands, and unreferenced view handlers as part of internal tool cleanup
- Pending AXAML now routes theme-sensitive icons and brush/color references through app-owned resource keys (`AppIcon.*`, `AppBrush.*`, `AppColor.*`) instead of referencing Semi palette tokens directly
- Pending changelist status refresh now checks `HasOpened` with bounded `p4 fstat -m1 -Olhp -Rco -e <change> //<client>/...` probes instead of relying on `p4 opened -So`, which can return no rows for workspaces without stream mappings
- Pending unresolved status parsing uses case-insensitive Perforce JSON deserialization so `HasUnresolved` is populated reliably from batched `p4 fstat` output
- Pending list refresh applies Perforce changelist/status results before Swarm review status returns; Swarm badges update asynchronously and stale Swarm responses are ignored when a newer refresh starts
