# UI Resource Migration Plan (AppIcon/AppBrush/AppVar)

Last updated: 2026-04-29

> **Comprehensive strategy document:** [`docs/src/content/docs/planning/ui-resource-abstraction-plan.md`](../planning/ui-resource-abstraction-plan.md)
> That document defines the full architecture, all three abstraction layers (AppIcon, AppBrush, AppVar),
> agent rules, exempt files, and the phased migration plan. This file tracks per-section **execution status**.

## Goal

Migrate feature code away from:

- raw `mdi-*` literals in view/viewmodel/service code
- direct `Semi*` token usage in feature code (brushes, colors, font sizes, spacing, border radius, icon sizes, etc.)

to app-owned semantic resources:

- `AppIcon.*` — icon glyph strings
- `AppBrush.*` — theme-aware brushes
- `AppVar.*` — layout variables (font sizes, spacing, thickness, corner radius, icon sizes, control heights)

This keeps provider/theme details centralized and makes user overrides in `usersettings.json` authoritative.

## Inventory (Current Baseline)

Scan commands used:

- `rg --files-with-matches --glob '!B4U.UI/Styles/**' --glob '!B4U/Styles/**' "mdi-[A-Za-z0-9-]+" B4U B4U.UI`
- `rg --files-with-matches --glob '!B4U.UI/Styles/Tokens/**' --glob '!B4U/Styles/**' "Semi(Color|Blue|Green|Orange|Red|Grey|Violet|White|Border)" B4U B4U.UI`

Current file counts:

- Raw `mdi-*` usage: 63 files
- Direct `Semi*` usage (outside token dictionaries): 42 files

### Raw `mdi-*` files

`B4U/Controls/FlatFileGridControl.axaml`  
`B4U/Controls/PendingChangelistSelectorControl.axaml`  
`B4U/Converters/CommandStatusConverters.cs`  
`B4U/Converters/DepotTreeItemConverters.cs`  
`B4U/Converters/FileConverters.cs`  
`B4U/Converters/NavViewModeConverters.cs`  
`B4U/Converters/SwarmReviewStateIconConverter.cs`  
`B4U/Converters/WorkspaceTreeItemConverters.cs`  
`B4U/Models/Bookmark.cs`  
`B4U/Models/ExternalToolDefinition.cs`  
`B4U/Models/LayoutDefinition.cs`  
`B4U/Services/ContextMenus/NavigatorContextMenuBuilder.cs`  
`B4U/Services/ContextMenus/OpenedFilesContextMenuBuilder.cs`  
`B4U/Services/ContextMenus/ShelvedFilesContextMenuBuilder.cs`  
`B4U/Services/ContextMenus/SubmittedFilesContextMenuBuilder.cs`  
`B4U/Services/ExternalToolService.cs`  
`B4U/Services/FileContextMenuService.cs`  
`B4U/Services/IconService.cs`  
`B4U/ViewModels/Dialogs/Base/ToolSettingsDialogViewModelBase.cs`  
`B4U/ViewModels/Dialogs/ExternalToolsDialogViewModel.cs`  
`B4U/ViewModels/Dialogs/HistoryToolSettingsDialogViewModel.cs`  
`B4U/ViewModels/Dialogs/LayoutEditorDialogViewModel.cs`  
`B4U/ViewModels/Dialogs/SettingsDialogViewModel.cs`  
`B4U/ViewModels/DockFactory.cs`  
`B4U/ViewModels/Tools/BookmarkToolViewModel.cs`  
`B4U/ViewModels/Tools/CommandLogViewModel.cs`  
`B4U/ViewModels/Tools/DiffDocumentViewModel.cs`  
`B4U/ViewModels/Tools/DiffToolViewModel.cs`  
`B4U/ViewModels/Tools/HistoryToolViewModel.cs`  
`B4U/ViewModels/Tools/NavToolViewModel.cs`  
`B4U/ViewModels/Tools/Pending/PendingViewModel.cs`  
`B4U/ViewModels/Tools/ResolveToolViewModel.cs`  
`B4U/ViewModels/Tools/SearchToolViewModel.cs`  
`B4U/ViewModels/Tools/UsersToolViewModel.cs`  
`B4U/ViewModels/Tools/WorkspacesToolViewModel.cs`  
`B4U/ViewModels/ToolViewModelBase.cs`  
`B4U/Views/Dialogs/ChangeGroupDialogView.axaml`  
`B4U/Views/Dialogs/ConnectionManagerDialogView.axaml`  
`B4U/Views/Dialogs/CreateReviewDialogView.axaml`  
`B4U/Views/Dialogs/ExternalToolsDialogView.axaml`  
`B4U/Views/Dialogs/GetRevisionDialogView.axaml`  
`B4U/Views/Dialogs/LayoutEditorDialogView.axaml`  
`B4U/Views/Dialogs/PasswordDialogView.axaml`  
`B4U/Views/Dialogs/PendingChangelistPickerDialogView.axaml`  
`B4U/Views/Dialogs/ProgressQueueDialogView.axaml`  
`B4U/Views/Dialogs/ReconcileDialogView.axaml`  
`B4U/Views/Dialogs/SettingsDialogView.axaml`  
`B4U/Views/Dialogs/ToolSettingsDialogView.axaml`  
`B4U/Views/Dialogs/WorkspaceDetailsDialogView.axaml`  
`B4U/Views/Dialogs/WorkspaceEditorDialogView.axaml`  
`B4U/Views/HeaderStatusView.axaml`  
`B4U/Views/LayoutSidebarView.axaml`  
`B4U/Views/MainWindow.axaml`  
`B4U/Views/Progress/ProgressItemView.axaml`  
`B4U/Views/Tools/BookmarkToolView.axaml`  
`B4U/Views/Tools/ChangeDetailsToolView.axaml`  
`B4U/Views/Tools/CommandLogView.axaml`  
`B4U/Views/Tools/DiffDocumentView.axaml`  
`B4U/Views/Tools/HistoryToolView.axaml`  
`B4U/Views/Tools/NavToolView.axaml`  
`B4U/Views/Tools/Pending/PendingChangeDetailsView.axaml`  
`B4U/Views/Tools/Pending/PendingView.axaml`  
`B4U/Views/Tools/ResolveToolView.axaml`  
`B4U/Views/Tools/SearchToolView.axaml`  
`B4U/Views/Tools/UsersToolView.axaml`  
`B4U/Views/Tools/WorkspacesToolView.axaml`

### Direct `Semi*` usage files (outside token dictionaries)

`B4U/App.axaml`  
`B4U/Behaviors/DragDrop/DropTargetBehavior.cs`  
`B4U/Behaviors/DragDrop/ListBoxDragBehavior.cs`  
`B4U/Behaviors/DragDrop/TreeDataGridDragBehavior.cs`  
`B4U/Common/Diff/DiffHeaderElementGenerator.cs`  
`B4U/Common/Diff/DiffLineBackgroundRenderer.cs`  
`B4U/Common/Diff/DiffLineNumberMargin.cs`  
`B4U/Common/Diff/Minimap.cs`  
`B4U/Controls/FlatFileGridControl.axaml`  
`B4U/Controls/SplashScreenControl.axaml`  
`B4U/Converters/CommandStatusConverters.cs`  
`B4U/Converters/SwarmReviewStateForegroundConverter.cs`  
`B4U/Services/ContextMenus/NavigatorContextMenuBuilder.cs`  
`B4U/Services/ContextMenus/ShelvedFilesContextMenuBuilder.cs`  
`B4U/Styles/Controls/Expander.axaml`  
`B4U.UI/Styles/Controls/Progress.axaml`  
`B4U.UI/Styles/Variables.axaml`  
`B4U/ViewModels/Tools/WorkspacesToolViewModel.cs`  
`B4U/Views/Dialogs/ConnectionManagerDialogView.axaml`  
`B4U/Views/Dialogs/CreateReviewDialogView.axaml`  
`B4U/Views/Dialogs/ExternalToolsDialogView.axaml`  
`B4U/Views/Dialogs/GetRevisionDialogView.axaml`  
`B4U/Views/Dialogs/HistoryToolSettingsDialogView.axaml`  
`B4U/Views/Dialogs/PendingChangelistPickerDialogView.axaml`  
`B4U/Views/Dialogs/ProgressQueueDialogView.axaml`  
`B4U/Views/Dialogs/ReconcileDialogView.axaml`  
`B4U/Views/Dialogs/SettingsDialogView.axaml`  
`B4U/Views/Dialogs/ToolSettingsDialogView.axaml`  
`B4U/Views/Dialogs/WorkspaceDetailsDialogView.axaml`  
`B4U/Views/HeaderStatusView.axaml`  
`B4U/Views/LayoutSidebarView.axaml`  
`B4U/Views/MainWindow.axaml`  
`B4U/Views/Progress/ProgressItemView.axaml`  
`B4U/Views/Tools/BookmarkToolView.axaml`  
`B4U/Views/Tools/ChangeDetailsToolView.axaml`  
`B4U/Views/Tools/CommandLogView.axaml`  
`B4U/Views/Tools/DiffDocumentView.axaml`  
`B4U/Views/Tools/HistoryToolView.axaml`  
`B4U/Views/Tools/NavToolView.axaml`  
`B4U/Views/Tools/Pending/PendingChangeDetailsView.axaml`  
`B4U/Views/Tools/Pending/PendingView.axaml`  
`B4U/Views/Tools/ResolveToolView.axaml`  
`B4U/Views/Tools/UsersToolView.axaml`  
`B4U/Views/Tools/WorkspacesToolView.axaml`  
`B4U/Views/ToolSwitcherView.axaml`

## Migration Order

## Section 1: Shell Chrome and Layout Sidebar

Status: Completed (this change set)

Scope:

- `B4U/Views/HeaderStatusView.axaml`
- `B4U/Views/MainWindow.axaml`
- `B4U/Views/LayoutSidebarView.axaml`
- `B4U.UI/Styles/AppIconResources.axaml` (added missing semantic keys)

Changes made:

- Replaced raw icon literals with `AppIcon.*` dynamic resources.
- Replaced direct `Semi*` brush keys in these views with `AppBrush.*`.
- Added missing keys:
  - `AppIcon.Action.CloseCircle`
  - `AppIcon.Entity.Bookmarks`
  - `AppIcon.Entity.ProgressDetails`

Exit criteria:

- No raw `mdi-*` in the three views above.
- No direct `Semi(Color|Blue|Green|Orange|Red|Grey|Violet|White|Border)` in those views.

## Section 2: Context Menu Builders and Shared Converters

Status: Completed (this change set)

Scope:

- `B4U/Services/ContextMenus/*.cs`
- `B4U/Services/FileContextMenuService.cs`
- `B4U/Converters/CommandStatusConverters.cs`
- `B4U/Converters/NavViewModeConverters.cs`
- `B4U/Converters/SwarmReviewStateIconConverter.cs`

Changes made:

- Replace icon string literals with semantic `AppIcon.*` keys.
- Route any direct `Semi*` brush lookups through `AppBrush.*` aliases.
- Add missing shared semantics to `AppIconResources.axaml` as needed.

Added semantic keys:

- `AppIcon.Status.SuccessOutline`
- `AppIcon.Status.ErrorOutline`
- `AppIcon.Status.WarningOutline`
- `AppIcon.Status.IdleOutline`
- `AppIcon.Status.Approved`
- `AppIcon.Status.NeedsRevision`
- `AppIcon.Status.Rejected`
- `AppIcon.Status.Draft`
- `AppIcon.Status.Archived`
- `AppIcon.Status.Dead`

Exit criteria:

- No raw `mdi-*` literals in:
  - `B4U/Services/ContextMenus/NavigatorContextMenuBuilder.cs`
  - `B4U/Services/ContextMenus/OpenedFilesContextMenuBuilder.cs`
  - `B4U/Services/ContextMenus/ShelvedFilesContextMenuBuilder.cs`
  - `B4U/Services/ContextMenus/SubmittedFilesContextMenuBuilder.cs`
  - `B4U/Services/FileContextMenuService.cs`
  - `B4U/Converters/CommandStatusConverters.cs`
  - `B4U/Converters/NavViewModeConverters.cs`
  - `B4U/Converters/SwarmReviewStateIconConverter.cs`
- No direct `Semi*` brush tokens in the updated context menu/converter files.

## Section 3: Tool and Dialog ViewModels (Icon Defaults)

Scope:

- `B4U/ViewModels/ToolViewModelBase.cs`
- `B4U/ViewModels/Tools/**/*.cs`
- `B4U/ViewModels/Dialogs/**/*.cs`
- `B4U/Models/LayoutDefinition.cs`
- `B4U/Models/ExternalToolDefinition.cs`
- `B4U/Models/Bookmark.cs`

Plan:

- Move persistent/default icon values from raw `mdi-*` literals to semantic keys where feasible.
- Keep user-configurable data fields backward compatible (do not break persisted values).
- Document fallback behavior where persisted values are still raw provider values.

## Section 4: High-Traffic Tool Views

Scope:

- `B4U/Views/Tools/NavToolView.axaml`
- `B4U/Views/Tools/Pending/PendingView.axaml`
- `B4U/Views/Tools/Pending/PendingChangeDetailsView.axaml`
- `B4U/Views/Tools/HistoryToolView.axaml`
- `B4U/Views/Tools/ChangeDetailsToolView.axaml`
- `B4U/Views/Tools/CommandLogView.axaml`
- `B4U/Views/Tools/ResolveToolView.axaml`
- `B4U/Views/Tools/BookmarkToolView.axaml`
- `B4U/Views/Tools/WorkspacesToolView.axaml`
- `B4U/Views/Tools/UsersToolView.axaml`

Plan:

- Convert raw icons to `AppIcon.*`.
- Replace direct `Semi*` feature references with `AppBrush.*`.
- Create new semantic keys only when reused in more than one surface.

## Section 5: Dialog Views

Scope:

- `B4U/Views/Dialogs/*.axaml`

Plan:

- Migrate dialog header/status/action icons to `AppIcon.*`.
- Migrate reusable warning/success/danger/info accents to `AppBrush.*`.
- Keep one-off decorative colors only if intentionally non-semantic.

## Section 6: Diff/Drag/Specialized Rendering Paths

Status: Completed (this change set)

Scope:

- `B4U/Common/Diff/*.cs`
- `B4U/Behaviors/DragDrop/*.cs`
- `B4U/ViewModels/Tools/WorkspacesToolViewModel.cs`
- `B4U/Converters/SwarmReviewStateForegroundConverter.cs`

Changes made:

- Replace hardcoded resource-token lookups (`Semi*`) with `AppBrush.*` aliases in resolver paths.
- Preserve current fallbacks for headless/tests and unresolved resources.
- Validate visually in-app and verify no regressions in hover/selection contrast.

Updated files:

- `B4U/Common/Diff/Minimap.cs`
- `B4U/Common/Diff/DiffLineBackgroundRenderer.cs`
- `B4U/Common/Diff/DiffLineNumberMargin.cs`
- `B4U/Common/Diff/DiffHeaderElementGenerator.cs`
- `B4U/Behaviors/DragDrop/DropTargetBehavior.cs`
- `B4U/Behaviors/DragDrop/ListBoxDragBehavior.cs`
- `B4U/Behaviors/DragDrop/TreeDataGridDragBehavior.cs`
- `B4U/ViewModels/Tools/WorkspacesToolViewModel.cs`
- `B4U/Converters/SwarmReviewStateForegroundConverter.cs`

Exit criteria:

- No direct `Semi(Color|Blue|Green|Orange|Red|Grey|Violet|White|Border)` lookups remain in the files above.
- Existing fallback brush behavior remains intact for runtime/resource-miss safety.
