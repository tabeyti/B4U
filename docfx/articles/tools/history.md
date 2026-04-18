# History Tool

**ViewModel:** `HistoryToolViewModel`  
**View:** `HistoryToolView.axaml`  
**Icon:** `mdi-history`  
**Singleton:** Yes

Shows revision history for selected files or directories.

---

## Overview

The History tool displays history for the currently selected depot path. It operates in two modes:
- **Changelist Mode**: Shows changelist history for directories (using `p4 changes`)
- **File History Mode**: Shows file revision history for individual files (using `p4 filelog`)

The tool automatically switches between modes based on whether a file or directory is selected in Nav, or through external tool request.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `ViewMode` | `HistoryViewMode` | Current view mode (Changelist or FileHistory) |
| `CurrentFilePath` | `string` | Depot path of file being viewed (file history mode) |
| `AllHistoryItems` | `ObservableCollection<HistoryTreeRowViewModel>` | All loaded CL revisions |
| `HistoryItems` | `ObservableCollection<HistoryTreeRowViewModel>` | Filtered CL revisions |
| `AllFileHistoryItems` | `ObservableCollection<FileHistoryRowViewModel>` | All loaded file revisions |
| `FileHistoryItems` | `ObservableCollection<FileHistoryRowViewModel>` | Filtered file revisions |
| `HistorySource` | `FlatTreeDataGridSource` | CL grid data source |
| `FileHistorySource` | `FlatTreeDataGridSource` | File history grid data source |
| `BindToSubmittedInstance` | `bool` | Auto-update from Change Details selection |
| `MaxResults` | `int` | Limit on revisions to fetch (10-10000) |
| `DescriptionFilter` | `string` | Filter by CL description |
| `UserFilter` | `string` | Filter by author |
| `ResultTotals` | `string` | Display of "X / Y" results |
| `UserSuggestions` | `ObservableCollection<string>` | Autocomplete for user filter |

---

## Features

### Dual View Mode

**Changelist Mode** (directories):
- Shows changelist history with: Change, Submitted date, User, Description
- Multi-select support (single-select when bound to Change Details)
- Double-click opens Change Details

**File History Mode** (files):
- Shows file revision history with: Rev, Change, Date, User, Action, Description
- Displays current file path in header
- Double-click diffs against previous revision
- Context menu with file-specific actions

### Filtering
- Description text filter (debounced 500ms)
- User autocomplete filter
- Configurable max results (persisted in UserSettings)
- Filters apply to both view modes

### Tool Settings
- `HasToolSettings = true` - Opens settings dialog
- Configurable: BindToSubmittedInstance, MaxResults
- Settings persisted via `UserSettings.HistoryTool`

### Lazy Loading
- Defers loading when tool is not visible
- Processes pending requests when tool becomes active
- Refreshes the current file or directory history whenever the tool becomes visible again
- Manual refresh reloads the current history target in place without tearing down the tool

### Refresh Behavior
- Changelist history rows are reconciled in place from History tool-owned changelist records instead of rebuilding the whole grid
- File history rows are updated in place by revision spec when the same file is reloaded
- Current history selection is restored after refresh when the same changelist or revision still exists

---

## Context Menu Actions

### Changelist Mode

| Action | Description |
|--------|-------------|
| Copy Changelist | Copies selected CL number(s) to clipboard |
| Open Change Details | Opens CL in Change Details tool |
| Undo Changes | Opens the submitted changelist undo dialog for one selected CL |

### File History Mode

| Action | Description |
|--------|-------------|
| Get This Revision | Syncs the selected file revision to workspace |
| Open Changelist Details | Opens the CL in Change Details tool |
| Diff Against Previous | Diffs selected revision against previous revision |
| Diff Against Workspace | Diffs selected revision against local workspace file |

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| â† | AppState | Subscribes to `ActiveFileRecord` for path |
| â†’ | AppState | Updates `ActiveChangeRecord` on selection |
| â† | Search / CommandRelayManager | Accepts explicit changelist result sets for external history flows |
| â†’ | Change Details | Can bind to file selection |
| â†’ | Diff | Can trigger diff between revisions |
| â†’ | UserSettings | Settings persistence |
| â†’ | CommandRelayManager | File history actions (sync, diff) |

---

## Data Flow

### Changelist Mode (Directory Selected)
```
AppState.ActiveFileRecord changes (IsDirectory = true)
    â†’ LoadChangelistHistoryAsync(record)
    â†’ ViewMode = Changelist
    â†’ p4 changes -l path/... (limited by MaxResults)
    â†’ History-owned changelist records reconciled
    â†’ UpdateView() builds HistoryItems
    â†’ ApplyFilters() applies description/user filters
```

### File History Mode (File Selected)
```
AppState.ActiveFileRecord changes (IsDirectory = false)
    â†’ LoadFileHistoryAsync(record)
    â†’ ViewMode = FileHistory
    â†’ CurrentFilePath = depotFile
    â†’ p4 filelog -m{MaxResults} depotFile
    â†’ AllFileHistoryItems populated from FileLogRecord
    â†’ ApplyFileHistoryFilters() applies description/user filters
```

---

## Key Methods

| Method | Description |
|--------|-------------|
| `LoadHistoryAsync(record)` | Routes to CL or file history based on IsDirectory |
| `LoadChangelistHistoryAsync(record)` | Fetches CL history for directory |
| `LoadFileHistoryAsync(record)` | Fetches file revision history |
| `ShowChangelistResultsAsync()` | Accepts external changelist results while keeping them owned by History |
| `UpdateView()` | Rebuilds CL display from History-owned changelist records |
| `ApplyFilters()` | Applies filters (routes to appropriate method) |
| `ApplyFileHistoryFilters()` | Applies filters to file history items |
| `GetRevision()` | Syncs selected file revision |
| `OpenChangeDetails()` | Opens CL details for selected file revision |
| `DiffAgainstPrevious()` | Diffs selected revision vs previous |
| `DiffAgainstWorkspace()` | Diffs selected revision vs local file |
| `OpenToolSettings()` | Opens settings dialog |
| `ResetForConnectionChange()` | Clears state on connection switch |

---

## Related Types

### FileHistoryRowViewModel
Row model for file history grid with properties:
- `Revision` (long): File revision number
- `Change` (long): Changelist number
- `DateTime`: Submission date
- `User`: Author
- `Action`: File action (add, edit, delete, etc.)
- `Description`: CL description
- `DepotFile`: Full depot path
- `RevisionSpec`: Formatted as `depotFile#revision`

### HistoryViewMode (enum)
- `Changelist`: Directory/CL history view
- `FileHistory`: File revision history view

---

## TODO / Planning

### Issues
- Every type of refresh clears the history grid. We want in place refreshes for passive refresh. Full clear refresh when history context changes.

### Incomplete Features

### Future Enhancements
- Get Revision context menu option for CL history items
- Diff between two selected file revisions (multi-select diff)
- Integration graph visualization for file history
