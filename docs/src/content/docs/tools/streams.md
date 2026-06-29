# Streams Tool

Use Streams to browse stream specs and stream relationships, switch stream work context, and open stream-related actions without leaving the dock layout.

## What You See

- List, Tree, and Graph view modes.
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

P4V has the most mature Stream Graph and stream administration workflows. B4U focuses on daily stream browsing, spec work, workspace switching, and a docked list/tree/graph view that routes into the rest of the client.

## Related Help

- [Daily Perforce Workflow](../workflows/daily-perforce.md)
- [Workspaces Tool](workspaces.md)
- [Command Log](command-log.md)

## TODO

- Document stream workspace settings in more detail, including when B4U creates versus switches workspaces.
- Add graph-mode screenshots covering focused depot context and related-node highlighting.
- Keep the advanced stream administration gap list aligned with the P4V comparison page.
