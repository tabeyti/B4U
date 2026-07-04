# Semi.Avalonia Page Scheme Migration Plan

## Overview

Avalonia 12 introduced a **page scheme** — a set of first-party controls (`ContentPage`, `NavigationPage`, `DrawerPage`, `TabbedPage`, `CarouselPage`) that provide structured navigation and layout patterns. Semi.Avalonia (≥ 12.0.0) ships themed control templates for all of them. This plan identifies B4U views that can benefit from adopting these controls and provides step-by-step migration instructions.

### Page Scheme Controls Reference

| Control | Purpose | Key Properties |
|---------|---------|----------------|
| `ContentPage` | Single-content page with optional header, top/bottom command bars | `Header`, `Content`, `TopCommandBar`, `BottomCommandBar`, `Background` |
| `NavigationPage` | Stack-based push/pop navigation with animated transitions and back button | `PushAsync()`, `PopAsync()`, `PopToRootAsync()`, `CurrentPage`, `BarHeight`, `IsBackButtonVisible` |
| `DrawerPage` | SplitView-based drawer with hamburger toggle; overlay/inline/compact modes | `Drawer`, `DrawerHeader`, `DrawerFooter`, `DrawerLength`, `CompactDrawerLength`, `DisplayMode`, `IsOpen`, `DrawerLayoutBehavior`, `Header` |
| `TabbedPage` | Tab-based navigation using Semi's Line/Card/Button tab themes | `TabPlacement` (Top/Bottom/Left/Right), children are `ContentPage` items; themes: default (Line), `CardTabbedPage`, `ButtonTabbedPage` |
| `CarouselPage` | Swipe/transition-based page carousel with `PipsPager` integration | `SelectedIndex`, `PageTransition`, children are `ContentPage` items |

### Prerequisites

- **Semi.Avalonia** ≥ 12.0.0 (`Irihi.Ursa.Themes.Semi` 2.0.0-rc2 already in B4U)
- **Avalonia** ≥ 12.0.0 (already in B4U)
- Page controls live in the `Avalonia.Controls` namespace via `Irihi.Avalonia.Shared` (transitive dep of Semi)

---

## Migration Candidates (ranked by priority)

### Priority 1: Settings Dialog → DrawerPage

**Current state:** `SettingsDialogView.axaml` uses a manual `Grid` with a left `u:SelectionList` sidebar and a right content area that switches visibility based on `SelectedPage`.

**Target:** Replace with `DrawerPage` in `CompactInline` or `Overlay` mode. Each settings section becomes a `ContentPage` child inside the drawer's content area.

**Why:** DrawerPage provides a built-in hamburger toggle, header/footer slots, and animated open/close. It eliminates ~40 lines of manual sidebar wiring and provides consistent Semi.Avalonia styling.

**Files to modify:**
- `B4U/Views/Dialogs/SettingsDialogView.axaml`
- `B4U/ViewModels/Dialogs/SettingsDialogViewModel.cs` (minor — expose selected page index)

**Steps:**

1. Replace the outer `Grid ColumnDefinitions="250,16,*"` with a `DrawerPage`:
   ```xml
   <DrawerPage Header="Settings"
               DrawerLength="250"
               DrawerLayoutBehavior="Split"
               IsOpen="True">
       <DrawerPage.Drawer>
           <!-- Move the existing u:SelectionList here -->
       </DrawerPage.Drawer>
       <DrawerPage.Content>
           <!-- Move the right-side content Border here, wrapped in ContentPage -->
       </DrawerPage.Content>
   </DrawerPage>
   ```

2. Keep the existing `u:SelectionList` and its `ItemTemplate` inside `DrawerPage.Drawer`. The `SelectionList.SelectedItem` binding to `SelectedPage` stays unchanged.

3. Wrap the content area in a `ContentPage` with `Header="{Binding SelectedPage.Title}"`. Move the existing `ScrollViewer` + `StackPanel` content sections inside.

4. Remove the manual `Grid.Column="0"` sidebar Border and `Grid.Column="2"` content Border — DrawerPage handles the split.

5. Remove the `Grid ColumnDefinitions="250,16,*"` and the 16px spacer column (DrawerPage has its own border between pane and content).

6. Verify the dialog still opens at `Width="1024" Height="768"` and that the drawer toggle button works.

7. Update `docs/src/content/docs/features/settings.md` (if it exists) to document the DrawerPage usage.

---

### Priority 2: Code Review Document → TabbedPage

**Current state:** `CodeReviewDocumentView.axaml` has a manual tab strip built with `u:SelectionList` + `StackPanel Orientation="Horizontal"` and tab content panels toggled via `IsVisible` bindings (`IsOverviewTabActive`, `IsFilesTabActive`, `IsThreadsTabActive`).

**Target:** Replace with `TabbedPage` using the default (Line) theme. Each tab becomes a `ContentPage` child.

**Why:** TabbedPage provides native tab strip rendering with Semi.Avalonia's Line/Card/Button themes, eliminating ~50 lines of manual tab strip XAML and the visibility-toggling pattern.

**Files to modify:**
- `B4U/Views/Tools/CodeReview/CodeReviewDocumentView.axaml`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewDocumentViewModel.cs` (minor — replace `ActiveTab` enum with `SelectedIndex` if needed)

**Steps:**

1. Identify the tab region: the `Grid Grid.Column="0" RowDefinitions="Auto,*"` block containing the `u:SelectionList` tab strip (rows 108–144) and the tab content `Grid Grid.Row="1"` (rows 147+).

2. Replace the entire tab region with:
   ```xml
   <TabbedPage TabPlacement="Top"
               SelectedIndex="{Binding ActiveTabIndex}">
       <ContentPage Header="Overview">
           <!-- Move existing Overview ScrollViewer content here -->
       </ContentPage>
       <ContentPage Header="Files">
           <!-- Move existing Files panel content here -->
       </ContentPage>
       <ContentPage Header="Threads">
           <!-- Move existing Threads panel content here -->
       </ContentPage>
   </TabbedPage>
   ```

3. In the ViewModel, add an `ActiveTabIndex` integer property (0=Overview, 1=Files, 2=Threads). Update the existing `ActiveTab` enum-based switching logic to set this index. The `IsOverviewTabActive` / `IsFilesTabActive` / `IsThreadsTabActive` computed properties can be removed since `TabbedPage` handles visibility automatically.

4. Remove the `u:SelectionList` tab strip, its `ItemTemplate`, and the `SelectionList.Indicator` border.

5. Remove the `IsVisible` bindings on each tab content section — `TabbedPage` shows only the active `ContentPage`.

6. The sidebar (right column) stays outside the `TabbedPage` in the same `Grid ColumnDefinitions="*,Auto"`.

7. Test that tab switching still triggers file loading and thread loading correctly.

8. Update `docs/src/content/docs/tools/code-review.md` to reflect the TabbedPage migration.

---

### Priority 3: Diff Comment Drawer → DrawerPage (replacing Ursa Drawer)

**Current state:** `DiffDocumentView.axaml` uses an `OverlayDialogHost` + Ursa `Drawer.Show` API to display a `DiffCommentDrawerView` on the right side. The drawer is opened imperatively from code-behind.

**Target:** Replace with an inline `DrawerPage` wrapping the diff editor content. The comment panel becomes the drawer pane that slides in from the right.

**Why:** `DrawerPage` provides a declarative, MVVM-friendly drawer with built-in open/close state binding (`IsOpen`), resize support, and consistent Semi theming. It eliminates the imperative `Drawer.Show` code-behind, the `OverlayDialogHost`, and the visual-tree drawer detection hack.

**Files to modify:**
- `B4U/Views/Tools/DiffDocumentView.axaml`
- `B4U/Views/Tools/DiffDocumentView.axaml.cs` (remove `ShowCommentDrawer`, drawer detection logic)
- `B4U/Views/Tools/DiffCommentDrawerView.axaml` (keep as-is, used inside DrawerPage.Drawer)
- `B4U/ViewModels/Tools/DiffDocumentViewModel.cs` (add `IsCommentDrawerOpen` property)

**Steps:**

1. In `DiffDocumentView.axaml`, wrap the main content grid in a `DrawerPage`:
   ```xml
   <DrawerPage DrawerPlacement="Right"
               DrawerLength="400"
               DrawerLayoutBehavior="Overlay"
               IsOpen="{Binding CommentOverlay.IsDrawerOpen}"
               Header="{x:Null}">
       <DrawerPage.Drawer>
           <local:DiffCommentDrawerView DataContext="{Binding CommentOverlay}" />
       </DrawerPage.Drawer>
       <DrawerPage.Content>
           <!-- Existing diff editor Grid goes here -->
       </DrawerPage.Content>
   </DrawerPage>
   ```

2. Add `[Reactive] private bool _isDrawerOpen;` to `DiffCommentOverlayViewModel`.

3. In `DiffDocumentView.axaml.cs`, replace `ShowCommentDrawer()` with setting `ViewModel.CommentOverlay.IsDrawerOpen = true`. Remove the `OverlayDialogHost`, `Drawer.Show` call, and the visual-tree drawer detection code.

4. Remove the `OverlayDialogHost` from the XAML (the `u:OverlayDialogHost Name="DiffCommentDrawerHost"` element).

5. Remove `using Ursa.Controls` and `using Avalonia.VisualTree` from the code-behind if no longer needed.

6. Update `docs/src/content/docs/tools/diff.md` to reflect the DrawerPage migration.

---

### Priority 4: Pending View → DrawerPage

**Current state:** `PendingView.axaml` uses a `Grid ColumnDefinitions="600,Auto,*"` with a left changelist panel, a `GridSplitter`, and a right detail panel (`PendingChangeDetailsView`).

**Target:** Replace with `DrawerPage` in `Split` mode. The changelist tree becomes the main content; the detail panel becomes the drawer pane on the right.

**Why:** DrawerPage provides collapsible detail panel behavior with animation, a hamburger toggle, and compact mode support. Users could collapse the detail panel to gain more changelist space without a manual GridSplitter.

**Complexity:** Medium-high. The Pending view has complex layout with an Options expander, changelist grid, shelved changelists, and the detail panel. The `GridSplitter` resize behavior would need to be replaced by `DrawerLength` (fixed width) or `CompactOverlay` mode.

**Files to modify:**
- `B4U/Views/Tools/Pending/PendingView.axaml`
- `B4U/ViewModels/Tools/Pending/PendingViewModel.cs` (add `IsDetailPanelOpen` property)

**Steps:**

1. Replace the outer `Grid ColumnDefinitions="600,Auto,*"` with:
   ```xml
   <DrawerPage DrawerPlacement="Right"
               DrawerLength="400"
               DisplayMode="CompactInline"
               CompactDrawerLength="0"
               IsOpen="{Binding IsDetailPanelOpen}"
               Header="{x:Null}">
       <DrawerPage.Drawer>
           <pnv:PendingChangeDetailsView DataContext="{Binding ChangeDetails}" />
       </DrawerPage.Drawer>
       <DrawerPage.Content>
           <!-- Move existing left panel (changelist grid) here -->
       </DrawerPage.Content>
   </DrawerPage>
   ```

2. Add `[Reactive] private bool _isDetailPanelOpen = true;` to `PendingViewModel`.

3. When a changelist is selected, set `IsDetailPanelOpen = true`. When deselected, optionally close.

4. Remove the `GridSplitter` (Column 1).

5. Test that the changelist grid fills available space and that the detail panel can be toggled.

---

### Priority 5: Change Details Document → ContentPage (structural)

**Current state:** `ChangeDetailsDocumentView.axaml` is a flat `UserControl` with a metadata header, description, and file list.

**Target:** Wrap in a `ContentPage` with `Header` bound to the change number. This provides a consistent header bar and enables future use inside `NavigationPage` for drill-down navigation.

**Why:** Low-effort structural alignment. If the Change Details tool is later embedded inside a `NavigationPage` (e.g., navigate from History → Change Details), it must be a `ContentPage`.

**Files to modify:**
- `B4U/Views/Tools/ChangeDetailsDocumentView.axaml`

**Steps:**

1. Wrap the root `u:LoadingContainer` in a `ContentPage`:
   ```xml
   <ContentPage Header="{Binding ChangeNumber, StringFormat='Change {0}'}">
       <u:LoadingContainer ...>
           <!-- existing content -->
       </u:LoadingContainer>
   </ContentPage>
   ```

2. Optionally add a `TopCommandBar` with refresh/action buttons currently inline in the header.

---

### Not Recommended for Migration

| View | Reason |
|------|--------|
| **MainWindow** | Already uses Dock.Avalonia for layout management. The sidebar/dock pattern is fundamentally different from DrawerPage's SplitView. Mixing Dock + DrawerPage would add complexity without benefit. |
| **BlameDocumentView / BlameToolView** | Simple single-content views with no tabs/navigation/drawer patterns. No benefit from page scheme. |
| **HistoryToolView** | Single TreeDataGrid view. No navigation pattern. |
| **NavToolView** | Tree-based navigation; already works well as-is. |
| **SearchToolView** | Simple search + results layout. |
| **WorkspacesToolView / UsersToolView** | Simple list views. |
| **Dialog views** (ConnectionManager, Submit, Reconcile, etc.) | Dialogs are modal overlays, not page-scheme targets. |

---

## Implementation Order

```
Phase 1 (Quick wins):
  ├── Priority 5: ChangeDetailsDocumentView → ContentPage wrapper
  └── Priority 3: DiffDocumentView → DrawerPage (replaces Ursa Drawer hack)

Phase 2 (Medium effort):  ✅ COMPLETED
  ├── Priority 2: CodeReviewDocumentView → TabbedPage  ✅
  └── Priority 1: SettingsDialogView → DrawerPage       ✅

Phase 3 (Higher effort):
  └── Priority 4: PendingView → DrawerPage
```

Phase 1 targets are low-risk and self-contained. Phase 2 is complete — both migrations build and all 511 tests pass. Phase 3 is the most complex due to the Pending view's layout intricacy.

### Phase 2 Completion Notes

**Priority 2 — CodeReviewDocumentView → TabbedPage:**
- Replaced `u:SelectionList` tab strip + `IsVisible`-toggled content panels with `TabbedPage` + three `ContentPage` children (Overview, Activity, Files Changed).
- ViewModel: replaced `string ActiveTab` + `IReadOnlyList<string> Tabs` with `int ActiveTabIndex`. Removed `IsOverviewTabActive`/`IsFilesTabActive`/`IsActivityTabActive` computed properties and `SetTab*` commands.
- `OnTabChanged` now uses integer index (0=Overview, 1=Activity, 2=Files Changed).
- Updated `$parent[ScrollViewer]` binding in Overview discussion to `$parent[UserControl]` since the ScrollViewer is now nested inside ContentPage/TabbedPage.
- 28 CodeReview document VM tests updated and passing.

**Priority 1 — SettingsDialogView → DrawerPage:**
- Replaced `Grid ColumnDefinitions="250,16,*"` with `DrawerPage` in `Split` mode (`DrawerLength="250"`, `IsOpen="True"`, `Header="{x:Null}"`).
- `u:SelectionList` sidebar moved into `DrawerPage.Drawer`; content area moved into `DrawerPage.Content`.
- 16px spacer column eliminated — `DrawerPage` handles the split natively.
- No ViewModel changes needed — `SelectedPage` and page visibility properties unchanged.

---

## Testing Checklist

For each migration:

- [ ] Visual regression: compare before/after screenshots
- [ ] Keyboard navigation: Tab/Shift+Tab, Enter, Escape work correctly
- [ ] Theme switching: verify Dark/Light/HighContrast themes render correctly
- [ ] Resize behavior: window resize doesn't break layout
- [ ] Data binding: all bindings still resolve (check debug output for binding errors)
- [ ] Existing unit tests pass (especially ViewModel tests)
- [ ] Add [AvaloniaFact] headless UI test if the view has interactive behavior

---

## Package Requirements

No new packages are needed. The page scheme controls are available through the existing dependency chain:

```
Irihi.Ursa.Themes.Semi (2.0.0-rc2)
  └── Semi.Avalonia (12.0.0)
       └── Irihi.Avalonia.Shared
            └── Avalonia (12.x) — defines ContentPage, NavigationPage, DrawerPage, TabbedPage, CarouselPage
```

All page controls are in the default Avalonia XML namespace (`https://github.com/avaloniaui`), so no additional `xmlns` declarations are required in XAML files.
