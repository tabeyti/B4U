# Tools Reference

Tools are the dockable work surfaces in B4U. Every registered tool can be opened from the sidebar, restored through layout persistence, and routed to from context menus or related tools. Tools stay inside the application shell so saved layouts remain reliable.

## Reading a tool

Table headers share a raised background. A message in the middle of an empty list suggests what to try next. You can still right-click the list or use the filters. If a list looks empty after a search, check the active filters before refreshing.

## Opening Tools

- Use the sidebar to open a registered tool.
- Press Ctrl+P to open the searchable tool palette. Use Up/Down to select a result, Enter to open it, and Esc to close the palette.
- Press Ctrl+G to open Go To Spec for a changelist, branch mapping, label, workspace, user, job, or stream.
- Use context-menu actions to route selected paths, changelists, streams, users, labels, and reviews to the relevant tool.
- Document-style tools use a live preview and can pin specific files, changelists, or review content.
- Saved layouts restore the dock arrangement and layout metadata.

Go To Spec routes known objects into their owning tool. Jobs are validated, but B4U does not currently provide a job-details tool.

Tool preferences can preserve view state such as filters, page sizes, layout modes, graph sizing, and selected views. Durable behavior settings appear under Settings > Tools when a tool provides them.

Press **Ctrl+F** in a filterable tool to open its filter bar when necessary and focus its primary text filter. Press it again while the filter has focus to collapse an expandable filter bar. Clicking a tool's blank background keeps the tool focused so the shortcut remains available without selecting a grid row. The shortcut is available in Users, History, Workspaces, Bookmarks, Command Log, Pending, Labels, Streams, Search, Code Review, Merge/Copy, and shared file grids.

Document-hosted tools support **Ctrl+W** for closing the active closable tab. Keyboard focus remains in the document shell after a close, so multiple tabs can be closed consecutively without clicking each next tab.

## Current Tool Catalog

| Tool | Primary Use | Notes |
|------|-------------|-------|
| [Nav](nav.md) | Browse depot and workspace paths | Routes selected files and folders into sync, reconcile, history, diff, bookmarks, Swarm, and file operations. |
| [Bookmarks](bookmarks.md) | Save frequently used paths and changelists | Supports file, folder, and changelist bookmarks with filtering and Nav/file handoff. |
| [Pending](pending.md) | Manage pending changelists, opened files, shelves, and local change groups | Includes split/changelist/details layouts, other-user view, Swarm status, submit, shelve, revert, resolve, and review entry points. |
| [Users](users.md) | Browse users and user context | Supports filtering, avatars/initials, history handoff, and workspace-owner handoff. |
| [Streams](streams.md) | Browse stream specs and stream relationships | List/tree/graph modes, filters, stream spec actions, current-stream marker, and workspace switching actions. |
| [Labels](labels.md) | Manage labels and labeled files | Create/edit/clone/delete labels, inspect label files, tag/untag files, and sync to labels. |
| [Workspaces](workspaces.md) | Browse and switch client workspaces | Owner filtering, current workspace indicator, details, and active workspace switching. |
| [Search](search.md) | Find submitted changelists | ID/range/path/user/client/status/description filters plus query planning and history/detail handoff. |
| [History](history.md) | View file or folder submitted history | Feeds Change Details, Diff, Blame, undo, and file actions. |
| [Resolve](resolve.md) | Resolve file conflicts | Docked queue with safe/auto/yours/theirs/merge choices, batch actions, compare actions, and output diagnostics. |
| [Command Log](command-log.md) | Inspect Perforce and Swarm traffic | Perforce, grouped command, and Swarm HTTP modes with filtering, detail text, copy helpers, and cancellation where supported. |
| [Revision Graph](revision-graph.md) | Visualize file revision relationships | File-centric graph with node selection, lane filtering, integration edges, and handoff to history/diff/blame/change details. |
| [Time-lapse](time-lapse.md) | Inspect line history for one file | Lightweight time-lapse-style attribution and revision context; not a full P4V Time-lapse replacement. |
| [Diff](diff.md) | Compare files, revisions, shelves, and review content | Docked preview plus pinned snapshot tabs, syntax-highlighted side-by-side editors, hunk navigation, selected-line revert, and review comment context. |
| [Blame](blame.md) | Show line attribution | Annotate-backed line ownership with related changelist and file handoff. |
| [Change Details](change-details.md) | Inspect submitted changelists | Submitted file list, description/user/client metadata, section layout preferences, and file actions. |
| [Code Review](code-review.md) | Work with Swarm/P4 Code Review in-client | Review list, review document, files, activity, participants, comments/replies/reactions/tasks, votes, transitions, and browser fallback. |
| [Merge and Copy](merge-copy.md) | Branch/integrate/copy workflows | Branch spec browsing/editing, branch diff/preflight, operation execution, and Resolve handoff. |

## Related Help

- [Features and Settings](../features/README.md)
- [B4U vs P4V](../b4u-vs-p4v.md)
- [Troubleshooting](../troubleshooting/README.md)
