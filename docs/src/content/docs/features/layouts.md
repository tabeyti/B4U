# Layouts Feature

**Status:** Implemented  
**Primary Types:** `LayoutDefinition`, `LayoutSettings`, `ILayoutService`, `LayoutService`, `LayoutSidebarViewModel`, `LayoutEditorDialogViewModel`

Layouts let users maintain multiple dock arrangements for the same application session model. Each layout stores its own metadata, icon/color identity, and serialized Dock.Avalonia state so users can switch between different working modes without rebuilding the UI each time.

---

## Overview

The layouts feature supports:

- Creating a new layout from the current dock arrangement
- Switching between saved layouts
- Editing layout metadata such as name, description, icon, and icon color
- Marking a layout as the default startup layout
- Saving the current dock state back into a specific layout
- Deleting non-active layouts and their associated persisted dock files

Layouts are represented in the UI by a compact layout list and also participate in the `ToolSwitcher` overlay so users can switch both tools and layouts from the keyboard flow. The layout list can be placed in the left rail, right rail, or header status area through Display settings.

---

## User Experience

### Layout List

The compact layout list shows one entry per layout using the layout's icon and configured color.

- Click a layout icon to switch to it
- Use the context actions to edit, save, or delete a layout
- The active layout is visually marked
- The default layout is identified separately from the currently active one

The layout list location is stored in `usersettings.json` as a shell preference, not in `layoutsettings.json`. This keeps per-user chrome preferences separate from saved Dock.Avalonia workspace layouts.

### Create Layout

Creating a layout captures the current dock state and stores it under a new `LayoutDefinition`.

Users can configure:

- `Name`
- `Description`
- `IconKey`
- `IconColor`
- `IsDefault`

New layouts are seeded from the current arrangement, not a blank shell. That makes layout creation effectively "save this current workspace as a reusable layout."

### Edit Layout

Editing changes metadata only:

- name
- description
- icon
- icon color
- default flag

Editing a layout does not itself change the dock arrangement file. Dock state changes are persisted through save operations.

### Save Layout

Saving writes the currently displayed dock arrangement into the selected layout's dedicated dock JSON file. This is available for the active layout and for sidebar-invoked targeted saves.

### Delete Layout

Deletion removes both the layout definition and its dock layout file, with guardrails:

- the last remaining layout cannot be deleted
- the active layout cannot be deleted

If the deleted layout was the default, another remaining layout becomes the new default.

---

## Metadata Model

`LayoutDefinition` stores the user-facing identity and persistence metadata for a layout.

| Property | Description |
|----------|-------------|
| `Id` | Stable layout identifier |
| `Name` | User-visible layout name |
| `Description` | Optional purpose/notes |
| `IconKey` | Material icon key used in layout UI |
| `IconColor` | Hex color used for the layout icon |
| `IsDefault` | Indicates startup/default layout |
| `DockLayoutFileName` | Per-layout dock state file name |
| `CreatedUtc` / `UpdatedUtc` | Audit timestamps |
| `SortOrder` | Sidebar ordering |

The built-in default layout is created through `LayoutDefinition.CreateDefault()` and uses:

- name: `Default`
- icon: `mdi-view-dashboard`
- color: `#4472C4`
- file: `layout-default.json`

---

## Color and Icon Selection

The layout editor dialog exposes both icon and color selection.

### Icons

- Icons use material icon keys
- The editor supports searching available icons
- Results are paged to keep the picker responsive
- The selected icon becomes the layout's identity in both the sidebar and switcher

### Colors

- Colors are selected through an HSV-backed color picker
- The persisted value is a hex string stored in `LayoutDefinition.IconColor`
- The color is display metadata only; it does not theme the full application

This keeps layouts visually distinct without tying the feature to a broader application-wide theming system.

---

## Architecture

### Core Types

| Type | Responsibility |
|------|----------------|
| `LayoutDefinition` | Per-layout metadata and file identity |
| `LayoutSettings` | Persistent collection of layouts plus active layout tracking |
| `ILayoutService` | Public API for create/edit/delete/switch/save |
| `LayoutService` | Business logic, validation, persistence, and events |
| `LayoutSidebarViewModel` | UI-facing layout list and commands |
| `ShellBarSurfaceViewModel` | Shared shell surface model that groups layouts, built-in tools, and external tools by configured location |
| `LayoutEditorDialogViewModel` | Create/edit dialog state and validation |
| `MainWindowViewModel` | Applies the selected layout to the dock host and composes shell bar category groups |

### Service Responsibilities

`LayoutService` owns layout lifecycle rules:

- ensuring a default layout exists
- validating names
- creating new layout definitions
- updating metadata
- deleting layout definitions and dock files
- switching the active layout
- saving the current dock arrangement into a layout file

`MainWindowViewModel` owns loading the actual dock tree for a chosen layout:

- read the selected layout's dock JSON
- deserialize with `IDockSerializer`
- initialize and restore the dock via `DockFactory` and `IDockState`
- reattach the `ToolSwitcher`
- fall back to a factory-created default layout if restore fails

This split keeps persistence/lifecycle logic in the service and the concrete dock-host application step in the shell ViewModel.

Tool activation is tolerant of saved or edited layouts that removed a previous host dock. `DockFactory.ShowTool(...)` validates that a tool's recorded owner is still part of the current root before reusing it; if the owner dock is detached, the tool is re-added to a live dock using the catalog's default dock preference first and another available tool dock as fallback.

---

## Persistence Model

Layout metadata is persisted in `layoutsettings.json` through `LayoutSettings`. Shell bar placement for the layout list and tool list is persisted separately in `usersettings.json`.

Dock state is persisted separately per layout:

- each layout gets its own JSON file via `LayoutDefinition.DockLayoutFileName`
- files live alongside `layoutsettings.json`
- the active layout is tracked by `ActiveLayoutId`

This means metadata and dock content are intentionally separated:

- `layoutsettings.json` stores the list of available layouts
- `layout-*.json` stores the actual dock arrangement for each layout

### Legacy Compatibility

Older builds stored dock JSON inline in `LayoutSettings.DockLayoutJson`. The current implementation still supports loading that legacy payload and migrates it into the active layout's dedicated dock file when possible.

---

## Runtime Flow

### App Startup

```text
MainWindowViewModel.LoadLayout()
    -> read LayoutSettings.ActiveLayout
    -> load dock JSON for that layout
    -> deserialize via IDockSerializer
    -> DockFactory.InitLayout(...)
    -> IDockState.Restore(...)
    -> ToolSwitcher.Initialize(...)
    -> LayoutService.SetCurrentLayout(...)
```

### Switching Layouts

```text
LayoutSidebarViewModel / ToolSwitcher
    -> ILayoutService.SwitchToLayoutAsync(layoutId)
    -> LayoutService updates ActiveLayoutId
    -> ActiveLayoutChanged event
    -> MainWindowViewModel reloads dock from selected layout
```

### Creating a Layout

```text
LayoutSidebarViewModel.CreateLayout()
    -> show LayoutEditor dialog
    -> LayoutService.CreateLayout(...)
    -> current dock state serialized
    -> new LayoutDefinition added to settings
    -> new per-layout dock JSON written
    -> LayoutsChanged event refreshes sidebar/switcher
```

### Saving a Layout

```text
Save command
    -> LayoutService.SaveLayout(...)
    -> serialize current dock tree
    -> write to layout-specific JSON file
    -> update UpdatedUtc
```

---

## Validation and Rules

Layout names must:

- be non-empty
- be 50 characters or fewer
- be unique case-insensitively

Default handling rules:

- only one layout should be marked default
- setting one layout as default clears the flag from the others
- if no layouts exist, a default layout is created automatically

Deletion rules:

- cannot delete the last remaining layout
- cannot delete the currently active layout

Restore behavior:

- if a saved dock payload fails to deserialize, B4Ufalls back to the default factory layout rather than failing startup

---

## Integration Points

| Component | Integration |
|-----------|-------------|
| `MainWindowViewModel` | Loads and swaps dock layouts |
| `ToolSwitcherViewModel` | Shows layouts in keyboard switcher overlay |
| `LayoutSidebarViewModel` | Layout list and command source for shell bar layout items |
| `ShellBarView` | Header, left rail, and right rail shell presentation with scroll/overflow access |
| `DockFactory` | Builds fallback/default dock tree |
| `IDockSerializer` / `IDockState` | Serialization and restore |
| `IDialogService` | Create/edit/delete confirmation flows |
| `INotificationService` | Success/error/warning user feedback |

---

## Notes

- Layouts change shell arrangement only. They do not replace tool-owned data or cross-tool state.
- The active layout can change which tools are visible and where they are docked, but tool state remains owned by the tools and services themselves.
- The current design is intentionally per-user and file-backed; there is no shared/team layout sync model at this time.
