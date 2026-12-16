# Cross-Tool Workflow Ownership

## Decision

User-visible operations that span tools are owned by focused workflow services rather than ViewModels, menu builders, or a global command relay.

Examples include sync, submit, reconcile, undo, resolve, bookmarks, diff routing, navigation, file opening, and refresh coordination. Each workflow exposes a narrow interface from `src/B4U/Services/Base/` and is wired in the composition root.

## Context-Menu Boundary

File context-menu builders use `IFileContextMenuCommandRelay` as a thin compatibility adapter because they need many cross-cutting actions. The adapter delegates to workflow services and must not own Perforce calls, dialogs, progress, subscriptions, or private workflow logic. Changelist menu services depend directly on the focused workflows they need.

## Why

This keeps views passive, prevents workflow duplication across entry points, makes orchestration independently testable, and avoids dependency cycles between tools and docking infrastructure.

## Rules

- Put orchestration in the service that owns the user-visible action.
- Keep ViewModels and menu builders responsible for state and delegation.
- Avoid making lower-level workflows depend on `DockFactory`.
- Resolve tool ViewModels lazily only where an existing lifecycle boundary requires it.
- Test routing, validation failures, cancellation, and refresh consequences at the workflow boundary.
