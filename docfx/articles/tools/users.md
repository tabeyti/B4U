# Users Tool

**ViewModel:** `UsersToolViewModel`  
**View:** `UsersToolView.axaml`  
**Icon:** `mdi-account-multiple`  
**Singleton:** Yes

Browse Perforce users.

---

## Overview

The Users tool displays all Perforce users with filtering and pagination. Users can be selected to view their submitted history or pending changes.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `AllUsers` | `ObservableCollection<UserRecord>` | All users |
| `DisplayableUsers` | `ObservableCollection<UserRecord>` | Filtered/paged |
| `UsersSource` | `FlatTreeDataGridSource` | Grid data source |
| `SelectedUser` | `UserRecord?` | Selected user |
| `TextFilter` | `string` | Filter by name/email |
| `CurrentPage` | `int` | Current page number |
| `PageSize` | `int` | Items per page |

---

## Features

### Display
- TreeDataGrid with user details
- Columns: Username, Full Name, Email, Type, Access Time

### Filtering
- Filter by username, full name, or email
- Pagination for large user lists

### User Details
- Username
- Full name
- Email address
- User type (standard, operator, service)
- Last access time

---

## Context Menu Actions

| Action | Description |
|--------|-------------|
| Show in History | Opens History tool filtered to user's submitted changes |
| Show Pending Changes | Opens Pending tool viewing user's pending changes |

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| -> | PerforceService | Fetches user list |
| -> | ToolNavigationService | Show user in history |
| -> | PendingViewModel | Switch to view user's pending changes |

---

## Show in History Flow

```
User right-clicks -> "Show in History"
    -> ToolNavigationService.ShowUserInHistoryAsync(username)
    -> p4 changes -u username (limited)
    -> HistoryToolViewModel receives explicit changelist results
    -> History tool activated
    -> History tool displays user's changes
```

---

## Future Enhancements
- User details dialog
- Email user action
- View user's workspaces
## Maintenance Notes

- Cleaned up stale imports during internal tool maintenance; no intended user-facing behavior change
