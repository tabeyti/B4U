# Shared UI Extraction

Date: 2026-07-03

## Direction

`B4U.UI` is the shared Avalonia UI resource library for B4U-family apps. It holds reusable visual language: semantic brushes, typography and spacing variables, theme schemes, and generic control styles.

The main `B4U` app remains responsible for app-specific views, view models, docking layout styles, markdown behaviors, and custom controls until those pieces are explicitly extracted.

## Current Shared Surface

- `B4U.UI/Styles/AppIconResources.axaml`
- `B4U.UI/Styles/AppVariableResources.axaml`
- `B4U.UI/Styles/AppColorResources.axaml`
- `B4U.UI/Styles/SemiOverrides.axaml`
- `B4U.UI/Styles/Variables.axaml`
- `B4U.UI/Styles/Schemes/*`
- `B4U.UI/Styles/Tokens/*`
- Generic control styles that do not reference B4U app types:
  - `AvaloniaEdit`
  - `ColorPickerButton`
  - `DataGrid`
  - `GridSplitter`
  - `ListBox`
  - `Progress`
  - `Separator`
  - `Ursa.Form`
  - `Ursa.Loading`

## Deliberately Not Shared Yet

These still live in `B4U/Styles` because they reference B4U-specific controls, converters, behaviors, views, or Dock integration:

- `Controls/Expander.axaml`
- `Controls/IconButton.axaml`
- `Controls/SelectionList.axaml`
- `Controls/Markdown.axaml`
- `CompactMode.axaml`
- `Dock/DockStyles.axaml`

Extract these only with their dependent controls/converters or after rewriting them to remove B4U app references.

## Consumers

- `B4U` references `B4U.UI` for shared resources and keeps app-specific styles local.
- `B4U.Diagnostics` references `B4U.UI` and loads the shared Semi theme overrides and common resources.

## Next Steps

1. Move shared C# constants/helpers (`AppBrushKeys`, `AppVarKeys`, `AppIconKeys`, `ThemeResourceResolver`) into `B4U.UI` after dependency review.
2. Extract reusable custom controls one at a time, starting with controls that do not depend on application services.
3. Continue migrating `B4U.Diagnostics` XAML from raw colors to `AppBrush.*` and `AppVar.*`.
4. Only extract Dock and Markdown styling if a second app actually needs those surfaces.
