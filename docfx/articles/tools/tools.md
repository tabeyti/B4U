# Tools Overview

B4U is organized around dockable singleton tools. Each major workflow lives in a tool panel that can be shown, hidden, docked, floated, and restored through saved layouts.

This page documents the shared tool model rather than the behavior of any one tool.

---

## Overview

Tools are the main user-facing work surfaces in the application.

Common characteristics:

- most tools are single-instance ViewModels registered as DI singletons
- each tool is hosted inside the Dock.Avalonia shell
- grid-heavy tools use the open-source `TreeDataGrid.Avalonia` fork so the app stays on Avalonia 12 without paid controls
- Avalonia 12 `TreeDataGrid` selection models are dispatcher-affine, so tool tests that construct or manipulate grid sources must run on the Avalonia UI thread
- tools are restored as part of the current layout
- tool activation can happen from the dock tabs, the tool switcher, command flows, or the right-hand tool bar
- tool-specific data is owned by the tool ViewModel or an associated service, not by a global application-state bucket

Individual tool behavior is documented in the per-tool pages in this section.

---

## Tool Architecture

All tools follow the same structural pattern:

1. `ViewModel`: derives from `ToolViewModelBase`
2. `View`: derives from `ReactiveUserControl<TViewModel>`
3. Registration: lazy singleton in `App.axaml.cs`
4. View lookup: mapped in `ViewLocator.cs`
5. Shell definition: registered in `IToolCatalogService` / `ToolCatalogService`
6. Dock placement: included in the shell through `DockFactory`

Related files:

- `B4U/ViewModels/Tools/`
- `B4U/Views/Tools/`
- `B4U/Services/ToolCatalogService.cs`
- `B4U/ViewModels/DockFactory.cs`
- `B4U/ViewLocator.cs`

For implementation steps, see [Adding a Tool](../development/adding-a-tool.md).

---

## Tool Ownership and Cross-Tool Coordination

The current tool architecture separates responsibilities more clearly than the older `AppState`-centric approach.

### Tool-Owned State

Each tool should own its own real working data:

- loaded result sets
- filters
- selections internal to the tool
- pagination or sort state
- refresh/reload behavior

Examples include search results, history result sets, pending changelist grids, and tool-specific configuration state.

### Shared Context

`AppState` remains for shared navigation/session context, such as:

- current depot path
- current local path
- active file selection
- active change selection
- connection/session-adjacent values that multiple tools react to

This means `AppState` is shared context, not the authoritative owner of every piece of UI data in the application.

### Cross-Tool Flows

When one tool needs another tool to react, the normal path is:

- use the focused workflow service that owns the user-visible action
- call explicit methods on the destination tool when appropriate
- use `AppState` only for shared shell context that multiple tools legitimately observe

This keeps tool boundaries clearer and reduces hidden coupling through "set a property and hope another tool interprets it correctly" flows.

---

## Docking Model

Native tool definitions live in `ToolCatalogService`. That catalog is the single shell-level source of truth for:

- which dockable tools exist
- which tools appear in the right-hand launcher
- which tools are part of the default layout
- which default dock region each tool belongs to

`DockFactory` then consumes that catalog to build and restore the Dock.Avalonia layout, while `MainWindowViewModel` and the shell launchers reuse the same catalog instead of carrying their own hardcoded tool lists.

Tools live inside the Dock.Avalonia layout managed by `DockFactory` and `MainWindowViewModel`.

Users can:

- keep tools docked in the main layout
- move tools between dock regions
- float tools into windows if supported by the dock host
- save those arrangements into named layouts

Tool visibility and arrangement are therefore layout concerns, while tool contents remain tool concerns.

---

## Tool Switcher

B4Uincludes a dedicated tool switcher overlay for keyboard-driven navigation.

**Primary Type:** `ToolSwitcherViewModel`

The switcher is an MRU-style overlay that combines:

- recent and available tools
- available layouts

### Purpose

The switcher supports fast navigation without requiring the user to hunt through dock tabs or sidebars.

### Behavior

- Opens as an overlay over the dock host
- Shows tools ordered by activation history
- Tracks focused/active tool changes from the live dock tree
- Supports quick-switch back to the previous tool
- Supports backward/forward traversal through tool history
- Includes a layouts pane so keyboard navigation can also switch the shell arrangement

### Data Sources

- tool entries come from the current dock tree and `ToolNavigationHistory`
- layout entries come from `ILayoutService`

This makes the switcher a shell-navigation feature rather than a separate source of truth.

---

## Right-Hand Tool Bar

B4U also exposes a persistent right-hand tool launcher bar through `ToolSidebarViewModel`.

This bar provides direct single-click access to the built-in tools opted into the sidebar by `ToolCatalogService`. At the time of writing it includes:

- Nav
- Bookmarks
- Pending
- Users
- Workspaces
- Search
- History
- Resolve
- Command Log
- Diff
- Blame

Selecting a built-in entry activates the corresponding singleton tool through `DockFactory.ShowTool(...)`.

External tool definitions that opt into `AddToToolsMenu` are also rendered in this bar below the built-in tool launchers. These entries:

- use the external tool's custom icon when available, otherwise its configured MDI icon
- launch the configured process directly instead of activating a dockable panel
- do not participate in the tool switcher MRU list

### Role in the Shell

The right-hand bar is:

- a fast launcher
- a stable home for common tool entry points
- separate from dock-tab state and from the MRU-focused switcher

It is intentionally different from the left-hand layout sidebar:

- left bar: shell layout selection and management
- right bar: tool activation

## External Tools Relationship

External tools are not the same thing as dockable B4Utools.

Dockable tools:

- are native B4Upanels
- participate in layouts
- are restored through the dock system
- are implemented as ViewModel/View pairs

External tools:

- are user-defined process launches
- are managed through `IExternalToolService`
- can appear in menus and context menus based on definition flags
- do not currently participate as native dockable panels

The shell may expose some external-tool launch points alongside native tools in the future, but that would still be a launcher integration, not a conversion of those external definitions into Dock.Avalonia tools.

---

## Tool Lifecycle

At a high level, a tool moves through this lifecycle:

```text
registered in DI
    -> placed into DockFactory layout
    -> restored/activated by current layout
    -> shown through dock interaction, tool bar, or switcher
    -> reacts to shared context and explicit commands
    -> owns and refreshes its own data
```

---

## Related Documents

- [Tools Index](README.md)
- [Adding a Tool](../development/adding-a-tool.md)
- [Layouts Feature](../features/layouts.md)
- [Architecture](../architecture.md)
