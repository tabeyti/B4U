# Bookmarks Tool

**ViewModel:** `BookmarkToolViewModel`  
**View:** `BookmarkToolView.axaml`  
**Icon:** `mdi-bookmark-multiple-outline`  
**Singleton:** Yes

Manage bookmarks for quick access to files, folders, and changelists.

---

## Overview

The Bookmarks tool provides quick access to frequently used depot paths and changelists. Bookmarks are connection-scoped and persisted in UserSettings.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `AllBookmarks` | `ObservableCollection<Bookmark>` | All bookmarks for current connection |
| `VisibleBookmarks` | `ObservableCollection<Bookmark>` | Filtered bookmarks |
| `BookmarkSource` | `FlatTreeDataGridSource<Bookmark>` | Grid data source |
| `SelectedBookmark` | `Bookmark?` | Currently selected bookmark |
| `TextFilter` | `string` | Filter by name/path |

---

## Bookmark Model

| Property | Type | Description |
|----------|------|-------------|
| `Id` | `Guid` | Unique identifier |
| `Name` | `string` | Display name |
| `Path` | `string` | Depot path or CL number |
| `Type` | `BookmarkType` | File, Folder, or Changelist |
| `ConnectionId` | `string` | Associated connection |

---

## Bookmark Types

| Type | Icon | Open Action | Show in Nav |
|------|------|-------------|-------------|
| `File` | `mdi-file-outline` | Opens in external editor | Navigates to file in depot tree |
| `Folder` | `mdi-folder-outline` | Opens in file explorer | Navigates to folder in depot tree |
| `Changelist` | `mdi-source-commit` | Opens in Change Details tool | N/A |

---

## Features

### Display
- TreeDataGrid with type icons
- Filter by name or path
- Connection-scoped (bookmarks filtered by active connection)

### Actions
- Double-click to open bookmark
- Context menu for additional actions

### Persistence
- Stored in UserSettings
- Survives application restart
- Scoped to connection

---

## Context Menu Actions

| Action | Description |
|--------|-------------|
| Open | Execute bookmark's open action |
| Show in Nav | Navigate to path in depot tree |
| Copy Path | Copy depot path to clipboard |
| Delete | Remove bookmark |

---

## Creating Bookmarks

Bookmarks can be created from:
- **Navigator (DepotTree)**: Right-click file/folder â†’ "Add Bookmark"
- **Future**: History tool, Change Details tool context menus

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| â†’ | CommandRelayManager | Open file, show in navigator, open change details |
| â†’ | IBookmarkService | CRUD operations for bookmarks |
| â†’ | UserSettings | Persistence |
| â† | FileContextMenuService | "Add Bookmark" context menu in Navigator |

---

## IBookmarkService

```csharp
public interface IBookmarkService
{
    IReadOnlyList<Bookmark> GetBookmarks(string connectionId);
    void AddBookmark(Bookmark bookmark);
    void RemoveBookmark(Guid id);
    void UpdateBookmark(Bookmark bookmark);
}
```

---

## Future Enhancements
- Bookmark folders/categories
- Bookmark ordering/drag-drop
- Import/export bookmarks
- Add bookmark from History tool
- Add bookmark from Change Details tool
