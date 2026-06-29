# Tools Overview

B4U tools are persistent dockable panels. The default layout creates a primary dock for workflow tools and a secondary dock for document-style tools such as Diff, Blame, Change Details, and Code Review. Tools can be pinned and restored, but they cannot float into separate native windows.

## How Tools Open

- The sidebar opens registered tools from the current catalog.
- Context menus and workflow services route selected paths, changelists, streams, users, labels, and reviews into the appropriate tool.
- Document-style tools keep a live preview and can create pinned tabs for specific files, changelists, or review content.
- Saved layouts restore both the dock arrangement and user-created layout metadata.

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
