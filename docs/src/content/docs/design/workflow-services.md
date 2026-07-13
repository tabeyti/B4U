# Workflow Services

Phase 5/6 of the command relay cleanup removed `CommandRelayManager` from the application. Cross-tool behavior is now owned by explicit workflow services and narrow adapters.

## Ownership

| Area | Owner |
| --- | --- |
| Startup and connection/session subscriptions | `ApplicationStartupService`, `ConnectionSessionCoordinator` |
| Tool navigation and activation | `IToolNavigationService`, `ToolNavigationService` |
| P4V-style Ctrl+G spec lookup | `IGoToSpecService`, `GoToSpecService` |
| Depot/local file opening | `IFileOpenService`, `FileOpenService` |
| Pending file prompts, checkout, add/delete, and file-state operations | `IPendingFileWorkflowService`, `PendingFileWorkflowService` |
| Sync, get revision, and remove from workspace | `ISyncWorkflowService`, `SyncWorkflowService` |
| Submit | `ISubmitWorkflowService`, `SubmitWorkflowService` |
| Reconcile apply | `IReconcileWorkflowService`, `ReconcileWorkflowService` |
| Undo submitted changes or file revisions | `IUndoWorkflowService`, `UndoWorkflowService` |
| Resolve tool launch | `IResolveWorkflowService`, `ResolveWorkflowService` |
| Bookmark creation | `IBookmarkWorkflowService`, `BookmarkWorkflowService` |
| Diff routing | `IDiffCoordinatorService`, `DiffCoordinatorService` |
| Refresh plans and visible-tool refresh | `IRefreshCoordinator`, `RefreshCoordinator` |

## Context Menu Adapter

File context menus still benefit from one adapter-facing surface because the menu builders need many cross-cutting actions. That surface is `IFileContextMenuCommandRelay`, implemented by `FileContextMenuCommandRelay`.

`FileContextMenuCommandRelay` must stay a thin adapter. It delegates to workflow services and should not own Perforce calls, dialog orchestration, progress logic, subscriptions, or private workflow helpers.

Changelist context menus do not use the adapter. `ChangelistContextMenuService` depends directly on the small workflow interfaces it needs.

## Dependency Injection Shape

The composition root is `App.axaml.cs`. Services are registered as Splat lazy singletons unless a factory is needed to break an existing ownership cycle.

Important acyclic rules:

- Do not make workflow services depend on `DockFactory` unless tool activation is their specific job.
- Do not register `DockFactory` as a provider for lower-level services.
- Use `DiffToolProvider` for `IDiffToolProvider`; it depends only on `DiffToolViewModel`.
- Keep `RefreshCoordinator` constructor-light. It resolves tool ViewModels only when refresh methods execute.
- Start runtime services after `MainWindow` is assigned. `RegisterServices(...)` only registers and finalizes IOC.

## Adding A New Cross-Tool Action

1. Put the orchestration in the workflow service that owns the user-visible action.
2. Add or extend a focused interface in `B4U/Services/Base/`.
3. Register the implementation in `App.axaml.cs`.
4. If a file context menu needs the action, add a pass-through method to `IFileContextMenuCommandRelay` and `FileContextMenuCommandRelay`.
5. Keep ViewModels and menu builders thin; they should delegate rather than duplicate Perforce orchestration.
6. Add focused tests for routing, validation failure, dialog cancellation, and refresh-plan behavior.
