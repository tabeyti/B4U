# Context Menus Feature

**Status**: Implemented

## Overview

B4Uuses two context-menu services:

- `B4U/Services/FileContextMenuService.cs` for depot, workspace, opened-file, shelved-file, and submitted-file selections.
- `B4U/Services/ChangelistContextMenuService.cs` for pending changelist rows and history changelist rows.

Both services build `MenuFlyout` instances at request time, adapt to the invoking ViewModel plus current selection, and route mutations through workflow services. File menus use the adapter-facing `IFileContextMenuCommandRelay`; changelist menus depend directly on the narrow workflow interfaces they need.

## Architecture

### Entry points

Context menus are attached through behaviors instead of code-behind event handlers:

- `B4U/Behaviors/TreeDataGridFileContextMenuBehavior.cs`
  Uses `IFileContextMenuService` for `TreeDataGrid`-based file and navigator views.
- `B4U/Behaviors/TreeDataGridChangelistContextMenuBehavior.cs`
  Uses `IChangelistContextMenuService` for changelist/history `TreeDataGrid` views.
- `B4U/Behaviors/PendingChangelistContextMenuBehavior.cs`
  Uses `IChangelistContextMenuService` for pending changelist row controls.

`B4U/Controls/FlatFileGridControl.axaml.cs` also auto-attaches `TreeDataGridFileContextMenuBehavior` when a flat file grid ViewModel enables file context menus.

### DI registration

The composition root registers the menu services and path resolver in `B4U/App.axaml.cs`:

- `ISelectionPathResolver -> SelectionPathResolver`
- `IFileContextMenuService -> FileContextMenuService`
- `IChangelistContextMenuService -> ChangelistContextMenuService`

### File menu flow

`FileContextMenuService` is now a dispatcher plus external-tool integration point. It no longer owns all menu composition inline.

1. `BuildFor(...)` receives the invoking control's `DataContext` plus selected row items.
2. `FileContextMenuSelectionFactory` converts raw objects into typed selection models.
3. `FileContextMenuService` dispatches to a context-specific builder.
4. External tool entries are appended for the resolved `ExternalToolContext`.
5. If nothing is available, the service returns a disabled `No actions available` item.

Typed selection models live in `B4U/Services/ContextMenus/FileContextMenuSelection.cs`:

- `NavigatorDepotSelection`
- `NavigatorWorkspaceSelection`
- `OpenedFilesSelection`
- `ShelvedFilesSelection`
- `SubmittedFilesSelection`
- `UnknownFileContextMenuSelection`

Context-specific builders live under `B4U/Services/ContextMenus/`:

- `NavigatorContextMenuBuilder`
- `OpenedFilesContextMenuBuilder`
- `ShelvedFilesContextMenuBuilder`
- `SubmittedFilesContextMenuBuilder`

Shared builder infrastructure:

- `FileContextMenuBuilderBase`
  Centralizes async click wiring, separators, and exception handling.
- `ContextMenuVisualFactory`
  Centralizes menu-item/icon creation and themed foreground coloring.
- `SelectionPathResolver`
  Centralizes depot/local path translation for navigator and workspace selections.

### Changelist menu flow

`ChangelistContextMenuService` handles row-level menus for:

- `PendingViewModel`
- `HistoryToolViewModel`

This service is separate from `FileContextMenuService` because the selection types, actions, and execution context are changelist-centric rather than file-centric.

### Command routing

Context-menu mutations must not perform Perforce work directly in the view layer.

- File/depot menus depend on `IFileContextMenuCommandRelay`.
- `FileContextMenuCommandRelay` implements `IFileContextMenuCommandRelay` and delegates to workflow services.
- Mark for Add and Mark for Delete route through `IPendingFileWorkflowService` and the shared `IFileOperationService`, keeping workspace file-state mutations out of the sync workflow.
- Changelist/history menus depend directly on narrow workflow interfaces such as submit, resolve, undo, and tool navigation.

This keeps ViewModels and behaviors thin and preserves the project rule that cross-tool mutations flow through the owning workflow service.

### External tools

Both menu services append external-tool entries from `IExternalToolService` when the selected context matches the tool's `ExternalToolContext` flags.

Current file-menu contexts exposed to external tools include:

- `DepotTree`
- `OpenedFiles`
- `ShelvedFiles`
- `SubmittedChange`

Current changelist-menu contexts exposed to external tools include:

- `PendingChangelist`
- `HistoryGrid`

## Available Actions By Context

### Navigator depot selection

Handled by `NavigatorContextMenuBuilder.BuildForDepot(...)`.

- `Checkout`
- `Checkout to {selected changelist}` when a non-default pending changelist is selected
- `Revert`
- `Get Latest`
- `Get Revision...`
- `Open`
- `Show in History`
- `Diff against latest revision`
- `Add Bookmark`
- `Copy depot path` / `Copy depot paths`
- `Copy local path` / `Copy local paths`

Directory selections are normalized through `SelectionPathResolver`, including `...` expansion for recursive depot operations where appropriate.

### Navigator workspace selection

Handled by `NavigatorContextMenuBuilder.BuildForWorkspace(...)`.

- `Checkout`
- `Revert`
- `Get Latest`
- `Get Revision...`
- `Open`
- `Show in History`
- `Diff against latest revision`
- `Add Bookmark`
- `Copy depot path` / `Copy depot paths`
- `Copy local path` / `Copy local paths`

Workspace selections use `SelectionPathResolver` to prefer known `DepotPath` mappings and fall back to relay-based local-to-depot resolution when necessary.

### Opened files grid

Handled by `OpenedFilesContextMenuBuilder`.

- `Open`
- `Show in Navigator`
- `Show in History`
- `Diff against have`
- `Diff against shelved`
- `Diff against latest revision`
- `Resolve...` or `Resolve {n} files`
  Enabled only when every selected file is unresolved.
- `Get Latest`
  Syncs selected opened files to head and refreshes pending state.
- `Revert` or `Revert {n} files`
- `Shelve` or `Shelve {n} files`
- `Copy depot path` / `Copy depot paths`
- `Copy local path` / `Copy local paths`

### Shelved files grid

Handled by `ShelvedFilesContextMenuBuilder`.

- `Open`
- `Show in Navigator`
- `Show in History`
- `Open diff in new tab`
- `Diff against workspace file`
- `Diff against have revision`
- `Diff against latest revision`
- `Unshelve` or `Unshelve {n} files`
- `Delete shelved file` or `Delete {n} shelved files`
- `Copy depot path` / `Copy depot paths`
- `Copy local path` / `Copy local paths`

### Submitted files in change details

Handled by `SubmittedFilesContextMenuBuilder`.

- `Open`
- `Show in Navigator`
- `Show in History`
- `Diff against previous`
- `Diff against workspace`
- `Open diff in new tab`
- `Diff against latest revision`
- `Copy depot path` / `Copy depot paths`
- `Copy local path` / `Copy local paths`

These actions are built from `DescribeFile` rows plus the active `ChangeDetailsViewModel.ChangeNumber`.

### Pending changelists

Handled by `ChangelistContextMenuService` when invoked from `PendingViewModel`.

- `Shelve all files`
- `Delete all shelved files`
- `Revert all files`
- `Revert all unchanged files`
- `Create Review`
- `Show Code Review`
- `Resolve...`
- `Delete changelist`
- `Ungroup change`

Availability is gated by selection state and pending-view ownership rules such as `IsViewingOtherUser`, default changelist restrictions, grouped state, unresolved state, and existing Swarm review state.

### History changelists

Handled by `ChangelistContextMenuService` when invoked from `HistoryToolViewModel`.

- `View Submitted Change`
- `Undo Changes...`
- `Copy Changelist`

When `HistoryToolViewModel.BindToSubmittedInstance` is enabled, opening a submitted change reuses the single bound change-details tool instance.
Undo is available for one selected submitted changelist row and opens the submitted changelist undo dialog.

## Adding Or Changing Actions

### File and depot actions

1. Add or extend the owning workflow service and, only when needed by file menus, add a pass-through on `IFileContextMenuCommandRelay` and `FileContextMenuCommandRelay`.
2. If the action needs new path translation rules, extend `ISelectionPathResolver` and `SelectionPathResolver`.
3. Add the menu item in the appropriate builder under `B4U/Services/ContextMenus/`.
4. Reuse `FileContextMenuBuilderBase.AddAsyncMenuItem(...)` and `ContextMenuVisualFactory` for consistent visuals and error handling.
5. Update tests in `B4U.Tests/FileContextMenuServiceTests.cs` and, if needed, `B4U.Tests/SelectionPathResolverTests.cs`.
6. Update this feature document.

### Pending/history changelist actions

1. Add the coordinating method to the owning workflow service or ViewModel, depending on whether the flow is cross-tool or local to the tool.
2. Add the action in `B4U/Services/ChangelistContextMenuService.cs`.
3. Reuse the service's `AddAction(...)` helper and existing `SafeRun(...)` error handling.
4. Update or add tests if coverage is affected.
5. Update this feature document.

## Testing

Current automated coverage includes:

- `B4U.Tests/FileContextMenuServiceTests.cs`
  Verifies representative menu composition and command routing for submitted, opened, shelved, and workspace navigator scenarios.
- `B4U.Tests/SelectionPathResolverTests.cs`
  Verifies depot/local path normalization and workspace fallback mapping.
- `B4U.Tests/ContextMenuVisualFactoryTests.cs`
  Verifies themed foreground application for menu items and icons.

## Notes

- The older `SelectionContext` / `ContextOrigin` model described in previous versions of this document is obsolete and is no longer part of the implementation.
- Pending changelist actions are not built by `FileContextMenuService`; they are handled by `ChangelistContextMenuService`.
- `FileContextMenuService` intentionally remains small and delegates context-specific composition to extracted builders under `B4U/Services/ContextMenus/`.
