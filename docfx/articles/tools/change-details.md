# Change Details Tool

**Tool ViewModel:** `ChangeDetailsToolViewModel`  
**Document ViewModel:** `ChangeDetailsViewModel`  
**Tool View:** `ChangeDetailsToolView.axaml`  
**Document View:** `ChangeDetailsDocumentView.axaml`  
**Icon:** `mdi-source-commit`  
**Singleton:** Yes

Displays details of submitted changelists.

---

## Overview

The Change Details tool shows comprehensive information about submitted changelists including metadata, description, and file list. It is a singleton tool that hosts submitted changelist documents in an inner document dock.

The tool follows the same shell model as Diff and Blame:
- `ChangeDetailsToolViewModel` owns the nested document dock.
- A permanent **Preview** document is reused for quick bound previews.
- Explicit opens create closable changelist document tabs.
- `ChangeDetailsViewModel` owns one submitted changelist document's metadata, file grid, filters, and row selection.

The submitted file list uses the shared flat file-grid infrastructure:
- `B4U/Controls/FlatFileGridControl.axaml`
- `B4U/ViewModels/FlatFileGridViewModelBase<T>`

The shared infrastructure provides the filter expander, pagination footer, row styling, and common file-grid behaviors.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `ChangeNumber` | `string` | CL number |
| `SubmittedBy` | `string` | Author (hyperlink to Users tool) |
| `Workspace` | `string` | Client workspace (hyperlink to details) |
| `SubmittedDate` | `DateTime` | Submission time |
| `Description` | `string` | CL description |
| `FileCount` | `int` | Number of files |
| `AllFiles` | `ObservableCollection<DescribeFile>` | All files in CL |
| `DisplayableFiles` | `ObservableCollection<DescribeFile>` | Filtered/paged files |
| `SelectedFile` | `DescribeFile?` | Currently selected file |
| `TextFilter` | `string` | Filter by path |
| `ActionFilter` | `string` | Filter by action type |
| `TypeFilter` | `string` | Filter by file type |
| `HeaderVisible` | `bool` | Toggle header visibility |
| `IsLivePreview` | `bool` | True for the reusable preview document |

---

## Features

### Header Display
- Change number
- Submitter hyperlink opens Users tool filtered to user
- Workspace hyperlink opens workspace details dialog
- Submission date
- Description rendered as markdown

### File List
- TreeDataGrid with file action, type, revision info
- Filtering by path, action, type
- Pagination for large changelists
- Shared grid shell reused with Pending file panes
- File selection updates shared `AppState` context

### Documents
- Bound previews reuse the permanent preview tab.
- Explicit opens create or activate a matching changelist tab.
- `Ctrl+W` closes the active snapshot tab and leaves the preview tab available.

### Hyperlinks
- **Submitter**: Opens Users tool filtered to that user
- **Workspace**: Opens read-only workspace details dialog

---

## Context Menu Actions

| Action | Description |
|--------|-------------|
| Copy Depot Path | Copy file depot path to clipboard |
| Diff Against Previous | Show diff vs previous revision |
| Diff Against Workspace | Diff the selected submitted revision against the current workspace file |
| Diff Against Latest Revision | Diff the selected submitted revision against depot `#head` |
| Get This Revision | Sync to this specific revision |

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| -> | AppState | Updates `ActiveDescribeFile` on selection |
| -> | Diff | Explicit file actions can open diffs |
| -> | History | Can bind history tool to file selection |
| <- | ToolNavigationService | Loaded via `OpenSubmittedChangeAsync` |

---

## Data Flow

```
ToolNavigationService.OpenSubmittedChangeAsync(changeRecord)
    -> ChangeDetailsToolViewModel.OpenSnapshotAsync(changeNumber)
    -> ChangeDetailsViewModel.LoadChangeAsync(changeNumber)
    -> p4 describe -s changeNumber
    -> Populate AllFiles, apply filters
    -> User selects file
    -> AppState.ActiveDescribeFile updated
    -> Diff tool receives explicit diff request
```

For preview/bound scenarios:

```
ToolNavigationService.OpenSubmittedChangeAsync(changeRecord, bindToSingleInstance: true)
    -> ChangeDetailsToolViewModel.ShowPreviewAsync(changeNumber)
    -> ChangeDetailsViewModel.LoadChangeAsync(changeNumber)
```

---

## Future Enhancements
- Collapse "eye" button should collapse not just the description, but also show a compacted view of the header as well (single line).
- Show file revision in the grid
- Add Bookmark context menu for files
- Integration with History tool binding
