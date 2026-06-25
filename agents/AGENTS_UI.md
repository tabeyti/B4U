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
- Override Semi.Avalonia through typed `ControlTheme` keys loaded after Semi resources.
- Create per-control override files under `B4U/Styles/Controls/`.

## UI resource abstraction: strict

B4U uses an app-owned semantic resource layer that decouples feature code from Semi.Avalonia internals. All feature code must use app-owned keys exclusively. This applies to Views, ViewModels, Converters, Services, Controls, and Behaviors.

Full plan and migration status: `docfx/articles/planning/ui-resource-abstraction-plan.md`

### Icons: AppIcon

- Never use raw `mdi-*`, `fa-*`, or any icon-provider literal in feature code.
- Always use `{DynamicResource AppIcon.*}` in XAML.
- Always use `AppIconKeys.*` in C#.
- XAML definitions: `B4U/Styles/AppIconResources.axaml`.
- C# definitions: `B4U/Common/AppIconKeys.cs`.
- If a needed key does not exist, add it to both files before using it.

### Brushes: AppBrush

- Never use `SemiColor*`, `SemiGrey*`, `SemiBlue*`, `SemiGreen*`, `SemiOrange*`, `SemiRed*`, `SemiViolet*`, `SemiTeal*`, or any raw `Semi*` brush/color in feature code.
- Always use `{DynamicResource AppBrush.*}` in XAML.
- Always use `AppBrushKeys.*` plus `ThemeResourceResolver.ResolveBrush(...)` in C#.
- XAML definitions: `B4U/Styles/Tokens/{Dark,Light,HighContrast}Overrides.axaml`.
- C# definitions: `B4U/Common/AppBrushKeys.cs`.
- If a needed key does not exist, add it to all three theme override files and `AppBrushKeys.cs` before using it.

### Layout variables: AppVar

- Never use `SemiFontSize*`, `SemiSpacing*`, `SemiThickness*`, `SemiBorderRadius*`, `SemiWidth*`, `SemiHeight*`, or `SemiFontWeight*` in feature code.
- Always use `{DynamicResource AppVar.*}` in XAML.
- Always use `AppVarKeys.*` plus `ThemeResourceResolver.ResolveDouble(...)` in C#.
- XAML definitions: `B4U/Styles/AppVariableResources.axaml`.
- C# definitions: `B4U/Common/AppVarKeys.cs`.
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

- `B4U/Styles/AppIconResources.axaml`: maps AppIcon to mdi.
- `B4U/Styles/AppVariableResources.axaml`: maps AppVar to Semi layout tokens.
- `B4U/Styles/Variables.axaml`: Semi token value overrides.
- `B4U/Styles/Tokens/*Overrides.axaml`: maps AppBrush to Semi brushes.
- `B4U/Styles/SemiOverrides.axaml`: theme loader.
- `B4U/Styles/Schemes/*.axaml`: theme loaders.
- `B4U/Styles/Controls/*.axaml`: control theme overrides.
- `B4U/Styles/Dock/DockStyles.axaml`: dock framework integration.
- `B4U/App.axaml` and `B4U/App.axaml.cs`: theme loading and font scaling.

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

## Data grids

- Use `TreeDataGrid` as the default grid control for flat and hierarchical data.
- Reuse a single `TreeDataGrid` implementation strategy across tools to minimize UI divergence.
- Treat this as a current project constraint, not a permanent rule. It may change if stronger open-source MIT-licensed controls become available.
- For flat file-list sections (pending files, submitted files, reconcile previews, label files), prefer `B4U/Controls/FlatFileGridControl.axaml` with an `IFlatFileGridViewModel` implementation instead of ad-hoc filter + pagination markup in each view.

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
