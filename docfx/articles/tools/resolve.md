# Resolve Tool

**ViewModel:** `ResolveToolViewModel`  
**View:** `ResolveToolView.axaml`  
**Icon:** `mdi-source-merge`  
**Singleton:** Yes

Dockable tool for resolving files with merge conflicts.

---

## Overview

The Resolve tool provides a modern interface for resolving Perforce file conflicts. It supports batch operations, individual file resolution, and integration with both internal and external diff tools.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `Items` | `ObservableCollection<ResolveItemViewModel>` | All resolve items in session |
| `ItemsSource` | `FlatTreeDataGridSource<ResolveItemViewModel>` | TreeDataGrid data source |
| `SelectedItem` | `ResolveItemViewModel?` | Currently selected file |
| `SelectedCount` | `int` | Number of selected rows |
| `RemainingCount` | `int` | Number of unresolved files remaining |
| `HasSession` | `bool` | Whether a resolve session is active |
| `SourceLabel` | `string` | Label describing launch source |
| `BatchSummary` | `string` | Summary of remaining files |
| `LastOutput` | `string` | Raw P4 command output |
| `UseExternalDiff` | `bool` | Toggle between internal and external diff |
| `IsInteractiveSessionActive` | `bool` | Whether interactive resolve is in progress |

---

## Resolve Actions

| Action | P4 Flag | Description |
|--------|---------|-------------|
| Safe | `-as` | Accept only safe (non-conflicting) merges |
| Auto | `-am` | Auto-merge where possible |
| ForceMerge | `-af` | Merge with conflict markers |
| AcceptYours | `-ay` | Keep your workspace version |
| AcceptTheirs | `-at` | Accept their (depot) version |

---

## Compare Actions

| Button | P4 Command | Description |
|--------|------------|-------------|
| Yours vs Base | `p4 diff file#base` | Compare workspace file against base revision |
| Theirs vs Base | `p4 diff2 base theirs` | Compare their revision against base revision |
| Yours vs Theirs | `p4 diff file#theirs` | Compare workspace file against their revision |

**Not Implemented:** "Base vs Merged Result" - requires generating merged result first.

---

## Features

### Display
- TreeDataGrid with virtualization for scalability
- Multi-select via row selection for batch operations
- File metadata display (change, action, type, base/theirs specs)
- Resolve preview text from P4 JSON output
- Collapsible command output panel

### Batch Operations
- Resolve all selected files with chosen action
- Resolve all remaining files
- Progress queue integration for large batches

### External Diff Integration
- Toggle appears when external diff is configured (Settings â†’ Diff)
- Compare buttons launch external diff application
- External diff fetches depot revisions to temp files via `p4 print -o`
- Variable substitution: `%1` (left), `%2` (right), `%t`/`%T` (labels)

### Interactive Session
- Single file details panel
- DiffChunkInfo display
- Accept Edit/Accept Merge actions
- Disabled top-level operations during interactive session

---

## Entry Points

| Source | Description |
|--------|-------------|
| Direct navigation | Click Refresh to load all unresolved files in workspace |
| Pending changelists | Context menu "Resolve..." when CL has unresolved files |
| Opened Files grid | Context menu "Resolve..." when selected files are unresolved |

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| â†’ | IResolveService | Load sessions, apply resolve actions |
| â†’ | IDiffCoordinatorService | Internal compare actions |
| â†’ | IExternalDiffService | External diff tool launching |
| â†’ | IRefreshCoordinator | Refresh opened files and pending status after resolve |
| â†’ | ProgressQueueViewModel | Batch operation progress |

---

## Resolve Flow

```
User triggers resolve (from Pending or Opened Files)
    â†’ ResolveService.LoadSessionAsync(files)
    â†’ Items populated with unresolved files
    â†’ User selects file(s)
    â†’ User chooses resolve action
    â†’ ResolveService.ApplyResolveAsync(items, action)
    â†’ Items updated (resolved items removed)
    â†’ RefreshCoordinator refreshes affected tools
```

---

## TODO / Planning

### Incomplete Features
- **Base vs Merged Result comparison**: Requires generating merged result first - deferred for future implementation
- **Extension-based diff tool selection**: Specify diff application by file extension (like P4V)

### Future Enhancements
- Three-way merge editor
- Conflict marker navigation
- Resolve history/undo
