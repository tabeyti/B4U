# Streams Tool

Use Streams to browse stream specs and stream relationships, switch stream work context, and open stream-related actions without leaving the dock layout.

## What You See

- The underline marks the current List, Tree, or Graph view. Filters wrap onto additional rows in a narrow dock.
- Depot, mainline, owner, type, parent, and text filters.
- Toggles for deleted streams and unloaded task streams.
- Configurable max results.
- Current workspace stream marker.
- Graph view with related-node highlighting, parent/child edges, focused depot context, and adjustable node width.
- Selected stream hint text for parent/integration context.

## Common Tasks

- Refresh and filter streams by depot, owner, type, parent, or text.
- View, edit, or create stream specs.
- Copy a stream path.
- Check out the current stream spec, or check out and edit it.
- Work in a selected stream or create/switch a workspace according to stream workspace settings.
- Show a stream in the Depot Tree.

## Behavior Notes

Private stream editing is guarded by the current workspace stream context. Public stream edits are confirmed before saving the spec directly.

Graph mode builds a local stream relationship graph from the loaded stream set. When a stream is focused, B4U keeps graph context within the same depot.

## B4U vs P4V

P4V has the most mature Stream Graph and advanced stream administration surface. B4U focuses on daily stream browsing, list/tree/graph modes, depot/type/owner/parent/text filters, deleted/task stream toggles, spec view/edit/create actions, stream checkout/edit, workspace switching, and docked handoff into Nav, Workspaces, and Command Log.

## Related Help

- [Workspaces Tool](workspaces.md)
- [Nav Tool](nav.md)
- [Command Log](command-log.md)
