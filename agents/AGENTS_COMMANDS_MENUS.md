# B4U Agent Guide: Command Coordination and Context Menus

Load this file when work touches cross-tool behavior, command routing, file actions, command results, refresh plans, or context menus.

## Command coordination

- `src/B4U/Services/CommandRelayManager.cs` handles cross-tool orchestration.
- It subscribes to selections/events and triggers other ViewModels/services.
- It provides async operations such as shelve, unshelve, reopen, revert, and delete.
- It produces `RefreshPlan` values to update affected grids.
- Add new cross-cutting commands here.
- Return structured `CommandResult` plus optional `RefreshPlan`.
- Keep ViewModels thin.
- Use `CommandRelayManager.ActivateDockable(...)` to bring tools into view.

## Context menus

- Use `src/B4U/Services/FileContextMenuService.cs` for context-aware file action menus.
- Menus adapt based on the source ViewModel.
- Delegate actions to `CommandRelayManager` for execution.

## Adding context menu actions

1. Add the command to `CommandRelayManager`.
2. Add a helper method in `FileContextMenuService`.
3. Call the helper from the appropriate `case` in `BuildFor`.
4. Use the `SafeRun` wrapper for exception handling.
