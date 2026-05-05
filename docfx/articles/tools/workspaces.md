# Workspaces Tool

**ViewModel:** `WorkspacesToolViewModel`  
**View:** `WorkspacesToolView.axaml`  
**Icon:** `mdi-laptop-account`  
**Singleton:** Yes

Browse and manage Perforce workspaces/clients.

---

## Overview

The Workspaces tool displays all Perforce workspaces accessible to the user, with filtering, pagination, and the ability to switch to a different workspace.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `AllWorkspaces` | `ObservableCollection<WorkspaceRecord>` | All workspaces |
| `DisplayableWorkspaces` | `ObservableCollection<WorkspaceRecord>` | Filtered/paged |
| `WorkspacesSource` | `FlatTreeDataGridSource` | Grid data source |
| `SelectedWorkspace` | `WorkspaceRecord?` | Selected workspace |
| `UserFilter` | `string` | Filter by owner |
| `CurrentPage` | `int` | Current page number |
| `PageSize` | `int` | Items per page |

---

## Features

### Display
- TreeDataGrid with workspace details
- Current workspace indicator (green checkmark in first column)
- Columns: Name, Owner, Host, Root, Access Time

### Filtering
- Filter by owner with autocomplete
- Pagination for large workspace lists

### Workspace Details
- Root path
- Host machine
- Last access time
- View mapping (in details dialog)

### Switch Workspace
- Context menu action to switch to different workspace
- Only available for workspaces on same server (validated by ServerId)
- Switch execution is centralized via `ConnectionManager.SwitchWorkspaceAsync(...)`
- Triggers workspace-dependent tool refresh:
  - Pending reset/reload
  - Navigator reset/reload (including workspace tree root update)
  - History cleared
  - Search cleared
  - Diff tools reset
- Updates current-workspace indicator in Workspaces without reloading the full tool
- Disabled for currently active workspace

---

## Context Menu Actions

| Action | Description |
|--------|-------------|
| Switch to Workspace | Switch active workspace (same server only) |
| View Details | Open read-only workspace details dialog |

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| -> | PerforceService | Fetches workspace list |
| -> | IDialogService | Workspace details dialog |
| -> | ConnectionManager | Executes workspace switch and updates active workspace context |
| -> | ConnectionSessionCoordinator | Workspace switch triggers dependent tool refresh |
| <- | AppState | Reads `UserInfo.ServerId` for server validation |

---

## Workspace Switch Flow

```text
User selects "Switch to Workspace"
  -> Validate same server (ServerId match)
  -> ConnectionManager.SwitchWorkspaceAsync(workspace)
  -> PerforceService client + AppState.UserInfo updated
  -> ConnectionSessionCoordinator.HandleWorkspaceSwitchAsync()
  -> Workspace-dependent tools reset/refreshed
  -> UI reflects new workspace context
```

---

## Issues
- No open workspace-switch issues currently tracked in this document.

## Future Enhancements
- Context Menu Options:
  - Open Folder - opens the workspace folder in the file manager they have
- Create new workspace (it's broken, or looks broken as fuck)
- Edit workspace mapping
- Delete workspace
