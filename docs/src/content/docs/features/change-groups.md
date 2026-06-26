# Change Groups Feature

**Status**: Implemented

## Overview

Change Groups (CGs) provide a way for users to organize related changelists under a single logical grouping. This helps manage multiple CLs that are tied to the same effort or feature.

---

## Key Concepts

- **Change Group**: A collection of CLs under a unique local ID
- **Single Membership**: A CL can belong to at most one CG
- **Connection-Scoped**: CGs are scoped to Connection+Client (server/port, user, workspace)
- **Persistent**: CGs are stored in `usersettings.json`

---

## Data Model

### ChangeGroup

```csharp
public class ChangeGroup
{
    public string Id { get; set; }           // Unique ID (GUID or cg_YYYYMMDD_RAND)
    public string Title { get; set; }        // User-visible name
    public ConnectionKey ConnectionKey { get; set; }  // Server, User, Client
    public List<string> ChangeIds { get; set; }       // Member CL IDs
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}
```

---

## UI Integration

### Pending View Layout

The Pending view displays groups in a unified list:
- **Change Groups section**: Collapsible groups with member CLs
- **Ungrouped CLs**: CLs not assigned to any group
- **Default CL**: Always shown at top

### Group Item Display

Each group shows:
- Title
- Member count badge
- Expansion state (collapsible)
- Context menu actions

---

## Operations

### Group Management

| Operation | Description |
|-----------|-------------|
| Create Group | Create new CG with unique title |
| Rename Group | Change CG title (must remain unique) |
| Delete Group | Remove CG (CLs become ungrouped) |

### CL Assignment

| Operation | Description |
|-----------|-------------|
| Assign to Group | Add CL to a group (removes from previous) |
| Remove from Group | Ungroup a CL |
| Move between Groups | Transfer CL from one group to another |

### Drag-Drop

- **Source**: Pending CL list items
- **Target**: Change Group headers
- **Routing**: Via `IDragDropService` to `IChangeGroupService` and `IPendingFileWorkflowService`

---

## Service API

```csharp
Task CreateChangeGroupAsync(string title)
Task RenameChangeGroupAsync(string groupId, string newTitle)
Task DeleteChangeGroupAsync(string groupId)
Task AssignChangesToGroupAsync(string groupId, IReadOnlyList<string> changeIds)
Task RemoveChangesFromGroupAsync(string groupId, IReadOnlyList<string> changeIds)
Task MoveChangesBetweenGroupsAsync(string sourceGroupId, string targetGroupId, IReadOnlyList<string> changeIds)
Task MergeChangeGroupAsync(string groupId, MergeOptions options)
```

---

## Validation Rules

- Title must be unique within Connection+Client (case-insensitive)
- Title allows: letters, numbers, spaces, `_`, `-`
- Cross-connection assignments are blocked
- Empty groups are allowed

---

## TODO / Planning

### Incomplete Features
1. **Group context menu add CL**: Failing to add CL to group through context menu - CL created but not selected on refresh
2. **Drag CL into Group**: Interaction not working properly

### Future Enhancements
- Manual ordering of groups
- Pinning groups
- Optional color tags
- Keyboard shortcuts
- Multi-select moves between groups
- Group-level actions (shelve all, revert all, etc.)
