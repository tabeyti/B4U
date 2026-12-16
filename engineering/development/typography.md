# Typography and Font Scaling

Last updated: 2026-04-27

## Overview

B4U uses Semi.Avalonia's design token system for all font sizes. Every text element in the application references a `SemiFontSize*` dynamic resource rather than a hardcoded numeric value. This ensures that the global font scale slider in Settings uniformly scales **all** text across the entire UI.

## Font Size Tokens

The tokens are defined in `src/B4U.UI/Styles/Variables.axaml` and map to the following base values (before scaling):

| Token Key              | Base Size (px) | Intended Use                        |
|------------------------|----------------|-------------------------------------|
| `SemiFontSizeSmall`    | 10             | Captions, badges, secondary labels  |
| `SemiFontSizeRegular`  | 12             | Body text, default control content  |
| `SemiFontSizeHeader6`  | 14             | Subheadings, toolbar labels         |
| `SemiFontSizeHeader5`  | 16             | Section headers, icon font sizes    |
| `SemiFontSizeHeader4`  | 18             | Dialog titles, prominent labels     |
| `SemiFontSizeHeader3`  | 20             | Tool headers                        |
| `SemiFontSizeHeader2`  | 24             | Page-level headings                 |
| `SemiFontSizeHeader1`  | 28             | Hero / splash text                  |
| `SemiFontSizeDisplay2` | 48             | Empty-state placeholder icons       |
| `SemiFontSizeDisplay1` | 64             | Hero / splash icons                 |

A second (commented-out) set of larger base values exists in `Variables.axaml` for reference but is not active.

## How Font Scaling Works

1. **User setting**: `UserSettings.FontScale` (default `1.0`, range `0.8`–`1.6`) is persisted in `usersettings.json`.
2. **Startup**: `App.OnFrameworkInitializationCompleted()` calls `ApplyFontScale(userSettings.FontScale)`.
3. **Capture**: `CaptureBaseFontSizes()` reads the original token values from the merged resource dictionary exactly once and caches them in `_baseFontSizes`.
4. **Scale**: For each token key, the scaled value is computed as `Math.Round(baseValue * clampedScale, 2)` and written back into `Application.Resources`, which propagates to every control that binds via `DynamicResource`.

Because the scaling loop only touches the eight `SemiFontSize*` keys, **any text that uses a hardcoded numeric `FontSize` will not scale** and will appear visually inconsistent when the user adjusts the slider.

### Key Files

- **Token definitions**: `src/B4U.UI/Styles/Variables.axaml`
- **Scaling logic**: `src/B4U/App.axaml.cs` — `ApplyFontScale()`, `CaptureBaseFontSizes()`
- **User config**: `src/B4U/Configuration/UserSettings.cs` — `FontScale`, `MinFontScale`, `MaxFontScale`

## Rules

### XAML

Always use `DynamicResource` (not `StaticResource`) so the value updates when the scale changes at runtime.

```xml
<!-- Correct -->
<TextBlock FontSize="{DynamicResource SemiFontSizeRegular}" Text="Hello" />

<!-- Wrong — will not scale -->
<TextBlock FontSize="12" Text="Hello" />
```

Choose the token that best matches the semantic role of the text, **not** the pixel value you want today. If the base sizes are adjusted in `Variables.axaml`, every consumer automatically picks up the change.

### C# Code-Behind and Services

When creating controls programmatically (e.g., context menu icons, drag-drop adorners), resolve the token from the application resource dictionary:

```csharp
// Correct — participates in font scaling
double fontSize = Application.Current!.GetResourceOrDefault<double>("SemiFontSizeHeader5", 16);
icon.FontSize = fontSize;

// Wrong — hardcoded, will not scale
icon.FontSize = 16;
```

If a resource lookup is impractical (e.g., in a hot path or a non-UI utility), document the exception with a comment explaining why the value is fixed.

### Choosing a Token

| If the text is…                        | Use                    |
|----------------------------------------|------------------------|
| A tiny badge, count, or caption        | `SemiFontSizeSmall`    |
| Normal body / list / grid text         | `SemiFontSizeRegular`  |
| A toolbar or secondary heading         | `SemiFontSizeHeader6`  |
| An icon inside a button or menu        | `SemiFontSizeHeader5`  |
| A dialog or section title              | `SemiFontSizeHeader4`  |
| A prominent tool-level header          | `SemiFontSizeHeader3`  |
| A page-level heading                   | `SemiFontSizeHeader2`  |
| Hero / splash / empty-state icon text  | `SemiFontSizeHeader1`  |
| Large empty-state placeholder icons    | `SemiFontSizeDisplay2` |
| Very large hero / splash icons         | `SemiFontSizeDisplay1` |

### Font Weights

Font weights also have tokens in `Variables.axaml`:

| Token Key               | Weight |
|--------------------------|--------|
| `SemiFontWeightLight`    | 200    |
| `SemiFontWeightRegular`  | 400    |
| `SemiFontWeightBold`     | 600    |
