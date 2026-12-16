# B4U Agent Guide: Avalonia UI

Load this file when work touches Avalonia views, XAML, styling, resources, bindings, grids, controls, or UI composition.

## Avalonia baseline

This is Avalonia, not WPF. Some concepts overlap, but many APIs and styling rules differ.

Reference: https://github.com/AvaloniaUI/Avalonia

## Views and styling

- Use XAML for layout and visuals. Avoid creating controls in code.
- Define styles and resources in dedicated resource dictionaries and merge them in `App.axaml`.
- Prefer `StaticResource` for immutable resources and `DynamicResource` when runtime updates are required.
- Do not edit Semi.Avalonia sources.
- For an unfamiliar upstream control, consult its installed/source-equivalent template first. The [Semi.Avalonia AI assistant reference](https://github.com/irihitech/Semi.Avalonia#ai-assistants) indexes upstream classes, themes, and tokens. Read the relevant section when needed and use B4U's semantic resources in feature XAML.
- Override Semi.Avalonia through typed `ControlTheme` keys loaded after Semi resources.
- Create reusable per-control override files under `src/B4U.UI/Styles/Controls/` when they do not depend on B4U app types. Keep B4U-specific overrides under `src/B4U/Styles/Controls/`.

## Tool visual language

- Tool roots should use `AppBrush.Surface.Primary` for the main body background.
- Toolbars, filter bars, section headers, rails, footers, and calm cards should use `AppBrush.Surface.Raised` with a one-sided `AppBrush.Border.Subtle` separator when separation is needed.
- Passive content wells such as preview bodies, details sidebars, command output, comment drawers, editor/composer containers, and alternate rows should use `AppBrush.Surface.Sunken`.
- Avoid full box outlines around normal layout panels. Prefer one-sided separators: header bottoms use `BorderThickness="0,0,0,1"` and side panels use `BorderThickness="1,0,0,0"`.
- Reserve `AppBrush.Border.Strong` for editable, focused, or composer-style containers. Do not use it for ordinary cards or passive panels.
- Use `AppBrush.Accent.Primary` or `AppBrush.Accent.Secondary` only for selected/active indicators and intentional emphasis, not for whole tool headers or splitters.
- Do not use `SystemAccentColor`, raw hex colors, or raw `Semi*` resources in feature XAML. Use app-owned `AppBrush.*`, `AppVar.*`, and `AppIcon.*` keys.
- Preserve semantic status colors for review state, warnings, danger, success, Perforce file state, task state, diff inserted/deleted regions, graph node/lane colors, and blame annotations.
- Splitters inside tools should use `Background="{DynamicResource AppBrush.Border.Subtle}"` and `Opacity="0.45"` unless Dock styling owns the splitter.
- List and grid rows should use `Surface.Primary` as the base, `Surface.Sunken` for alternate rows, `Fill.Subtle` for hover, and a small accent indicator or raised selected surface for selection. Do not add a full 1px border around every row.
- Compact `u:SelectionList` mode switchers should use muted inactive text and a small `AppBrush.Accent.Primary` indicator. Avoid filled selection blocks unless the control is a wizard/sidebar stepper.
- Prefer `FlatFileGridControl` for file-list sections. Parent sections should usually use `Surface.Primary`; the shared control supplies its own header, grid, and totals surfaces.
- Be conservative in diff, blame, merge, and revision graph views. Apply the surface hierarchy to chrome, headers, sidebars, and splitters, but do not alter editor theme colors, diff colors, graph readability colors, or blame annotation colors without checking readability.

## UI resource abstraction: strict

B4U uses an app-owned semantic resource layer that decouples feature code from Semi.Avalonia internals. All feature code must use app-owned keys exclusively. This applies to Views, ViewModels, Converters, Services, Controls, and Behaviors.

Full plan and migration status: `docs/src/content/docs/planning/ui-resource-abstraction-plan.md`

### Icons: AppIcon

- Never use raw `mdi-*`, `fa-*`, or any icon-provider literal in feature code.
- Always use `{DynamicResource AppIcon.*}` in XAML.
- Always use `AppIconKeys.*` in C#.
- XAML definitions: `src/B4U.UI/Styles/AppIconResources.axaml`.
- C# definitions: `src/B4U/Common/AppIconKeys.cs`.
- If a needed key does not exist, add it to both files before using it.

### Brushes: AppBrush

- Never use `SemiColor*`, `SemiGrey*`, `SemiBlue*`, `SemiGreen*`, `SemiOrange*`, `SemiRed*`, `SemiViolet*`, `SemiTeal*`, or any raw `Semi*` brush/color in feature code.
- Always use `{DynamicResource AppBrush.*}` in XAML.
- Always use `AppBrushKeys.*` plus `ThemeResourceResolver.ResolveBrush(...)` in C#.
- XAML definitions: `src/B4U.UI/Styles/Tokens/{Dark,Light,HighContrast}Overrides.axaml`.
- C# definitions: `src/B4U/Common/AppBrushKeys.cs`.
- If a needed key does not exist, add it to all three theme override files and `AppBrushKeys.cs` before using it.

### Layout variables: AppVar

- Never use `SemiFontSize*`, `SemiSpacing*`, `SemiThickness*`, `SemiBorderRadius*`, `SemiWidth*`, `SemiHeight*`, or `SemiFontWeight*` in feature code.
- Always use `{DynamicResource AppVar.*}` in XAML.
- Always use `AppVarKeys.*` plus `ThemeResourceResolver.ResolveDouble(...)` in C#.
- XAML definitions: `src/B4U.UI/Styles/AppVariableResources.axaml`.
- C# definitions: `src/B4U/Common/AppVarKeys.cs`.
- If a needed key does not exist, add it to both files before using it.
- Exception: `App.axaml` global style selectors and `App.axaml.cs` font scaling may use `Semi*` keys directly because they write to both namespaces.

### Hardcoded values

- Never hardcode numeric `FontSize`, pixel `Margin`/`Padding`, or `CornerRadius` in feature XAML.
- Always use the appropriate `AppVar.*` token.
- Exception: one-off pixel-perfect adjustments must include a XAML comment explaining why.

### Adding new resource keys

1. Name by semantic purpose, not visual value. Example: `AppBrush.Review.Approved`, not `AppBrush.Green5`.
2. Add the XAML resource to the appropriate dictionary files.
3. Add the matching C# constant in the corresponding `*Keys.cs` file.
4. For brushes, add aliases in all three theme override files.

### Exempt files where Semi or raw icon-provider tokens are allowed

- `src/B4U.UI/Styles/AppIconResources.axaml`: maps AppIcon to mdi.
- `src/B4U.UI/Styles/AppVariableResources.axaml`: maps AppVar to Semi layout tokens.
- `src/B4U.UI/Styles/Variables.axaml`: Semi token value overrides.
- `src/B4U.UI/Styles/Tokens/*Overrides.axaml`: maps AppBrush to Semi brushes.
- `src/B4U.UI/Styles/SemiOverrides.axaml`: theme loader.
- `src/B4U.UI/Styles/Schemes/*.axaml`: theme loaders.
- `src/B4U.UI/Styles/Controls/*.axaml`: reusable control theme overrides.
- `src/B4U/Styles/Controls/*.axaml`: B4U-specific control overrides.
- `src/B4U/Styles/Dock/DockStyles.axaml`: dock framework integration.
- `src/B4U/App.axaml` and `src/B4U/App.axaml.cs`: theme loading and font scaling.

### Resource quick reference

| Need | XAML | C# |
|---|---|---|
| Icon glyph | `{DynamicResource AppIcon.Action.Save}` | `AppIconKeys.ActionSave` |
| Theme brush | `{DynamicResource AppBrush.Success}` | `ThemeResourceResolver.ResolveBrush(AppBrushKeys.Success, Brushes.Green)` |
| Font size | `{DynamicResource AppVar.FontSize.Regular}` | `ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeRegular, 12)` |
| Spacing | `{DynamicResource AppVar.Spacing.Tight}` | `ThemeResourceResolver.ResolveDouble(AppVarKeys.SpacingTight, 8)` |

## Data binding

- Use compiled bindings only. Do not use reflection bindings.
- Set explicit `x:DataType` on all binding scopes, including views, `DataTemplate`s, control themes, and resources.
- Keep bindings one-way unless user input must update the ViewModel.
- Use `DataTemplate`s or the custom non-reflection `ViewLocator` for view lookup.

## Existing keyboard and focus patterns

- For tool Ctrl+F filters, attach `FilterShortcutBehavior` to the view with `TargetName` and optional `ExpanderName`; it handles background focus and repeated Ctrl+F toggling.
- For docked-document Ctrl+W behavior, use `DocumentToolShellView` / `CloseDocumentShortcutBehavior`; the shared shell restores focus to the next active document.

## Data grids

- Use `TreeDataGrid` as the default grid control for flat and hierarchical data.
- Reuse a single `TreeDataGrid` implementation strategy across tools to minimize UI divergence.
- Treat this as a current project constraint, not a permanent rule. It may change if stronger open-source MIT-licensed controls become available.
- For flat file-list sections (pending files, submitted files, reconcile previews, label files), prefer `src/B4U/Controls/FlatFileGridControl.axaml` with an `IFlatFileGridViewModel` implementation instead of ad-hoc filter + pagination markup in each view.
- For row double-click actions, reuse `TreeDataGridRowDoubleTapCommandBehavior` and bind a ViewModel command that accepts the row item. Do not depend on selection timing or add `DoubleTapped`/`RowPrepared` handlers in code-behind.

## Resizable sections

- For split-pane layouts with collapsible child sections, do not let a `GridSplitter` resize a collapsed header row directly. Put related collapsible sections inside one outer resizable row, switch collapsed body rows to `Auto`, clamp actual `RowDefinition.MinHeight`, and hide splitters when both adjacent bodies are collapsed.
- When mutating `RowDefinitions` from code-behind, use named row-index constants instead of numeric indices.

## Custom controls

- Use `StyledProperty` only for values that must participate in styling.
- Prefer `DirectProperty` for non-styled properties to avoid extra overhead.
- Prefer custom controls or re-templating through control themes instead of CRUD-style UI when it improves UX.

## Standard view namespaces

Views should include these namespaces when relevant:

```xml
xmlns:vm="using:B4U.ViewModels"
xmlns:view="using:B4U.Views"
xmlns:behav="using:B4U.Behaviors"
xmlns:common="using:B4U.Common"
xmlns:conv="using:B4U.Converters"
xmlns:u="https://irihi.tech/ursa"
xmlns:i="clr-namespace:Projektanker.Icons.Avalonia;assembly=Projektanker.Icons.Avalonia"
```
