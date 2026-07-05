# Tools Overview

B4U tools are persistent dockable panels. The default layout creates a primary dock for workflow tools and a secondary dock for document-style tools such as Diff, Blame, Change Details, and Code Review. Tools can be pinned and restored, but they cannot float into separate native windows.

## How Tools Open

- The sidebar opens registered tools from the current catalog.
- Ctrl+P opens the tool palette. Type to filter registered tools in real time, use Up/Down to move selection, Enter to open the selected tool, and Esc to close the palette.
- Ctrl+G opens Go To Spec. Changelist is the default target. Use Up/Down to choose Changelist, Branch Mapping, Label, Workspace, User, Job, or Stream, then Enter to open the spec or Esc to close.
- Context menus and workflow services route selected paths, changelists, streams, users, labels, and reviews into the appropriate tool.
- Document-style tools keep a live preview and can create pinned tabs for specific files, changelists, or review content.
- Saved layouts restore both the dock arrangement and user-created layout metadata.

## Tool Palette

The tool palette is a keyboard-first launcher for dockable tools. It uses the same `ToolCatalogService` catalog as the sidebar and default dock layout, so registered tools appear in the palette without separate setup. `ToolPaletteService` owns palette tool discovery and activation, while `ToolPaletteViewModel` owns search text, filtered results, selection, and open/close state.

The palette is intentionally limited to tool activation. It does not switch layouts, execute external tools, or run command actions; Ctrl+Tab remains the history/layout switcher.

## Go To Spec

Go To Spec is a P4V-style keyboard shortcut for opening known Perforce specs by identifier. It is owned by `GoToSpecViewModel` and `GoToSpecService`, not by individual views.

Current routing:

- Changelist opens Change Details through `IToolNavigationService`.
- Branch Mapping opens Merge & Copy and selects the branch spec.
- Label opens Labels and selects the label.
- Workspace opens Workspaces and shows the workspace details dialog.
- User opens Users filtered to the user.
- Stream opens Streams and selects the stream.
- Job validates that a matching job exists and notifies that B4U does not yet have a job details tool.

Missing specs produce a warning notification instead of leaving the dialog open silently.

## Current Registered Tools

The current catalog is: Nav, Bookmarks, Pending, Users, Streams, Labels, Workspaces, Search, History, Resolve, Command Log, Revision Graph, Time-lapse, Diff, Blame, Change Details, Code Review, and Merge & Copy.

There is no standalone Branches dockable tool. Classic branch-spec work is surfaced through Merge & Copy.

## Preferences and Settings

Tool preferences persist view state such as filters, page sizes, layout modes, graph sizing, or selected view modes when a tool registers those values. Tool settings are for durable behavior choices and appear under Settings > Tools when a tool exposes a settings dialog.

## Related Help

- [Tool Preferences](../development/tool-preferences.md)
- [Layouts](../features/layouts.md)
- [Tools Reference](README.md)

## TODO

- Add a generated or easily auditable tool catalog table so this page stays in sync with `ToolCatalogService`.
- Document restored-tool behavior for older saved layouts in more detail.
