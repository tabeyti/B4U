# UI Resource Abstraction Plan

Last updated: 2026-04-29 (Phase 0 + Phase 3 + Phase 4 Icons complete)

## Problem Statement

B4U currently has **deep coupling to Semi.Avalonia resource tokens** across feature code. Raw `mdi-*` icon literals, direct `SemiColor*`/`SemiGrey*`/`SemiBlue*` brush tokens, and `SemiFontSize*`/`SemiSpacing*`/`SemiWidth*` layout tokens are scattered throughout Views, ViewModels, Converters, Services, and Controls.

This causes three problems:

1. **Theme portability** — Switching away from Semi.Avalonia (or upgrading to a breaking version) requires touching hundreds of files instead of a handful of abstraction dictionaries.
2. **Agent pollution** — AI agents spinning up on this codebase copy existing patterns and introduce *more* raw Semi/mdi references instead of using the app-owned semantic layer.
3. **Consistency** — Developers and agents independently pick different Semi tokens for the same semantic concept (e.g., `SemiGreen5` vs `SemiColorSuccess` for "success"), producing visual inconsistencies.

## Current State (Audit 2026-04-29)

### What exists today

| Layer | File(s) | Purpose |
|-------|---------|---------|
| **Icon abstraction** | `B4U/Styles/AppIconResources.axaml` | ~152 `AppIcon.*` string keys mapping to `mdi-*` values |
| **Icon C# keys** | `B4U/Common/AppIconKeys.cs` | ~147 `const string` mirrors for code-behind / ViewModel use |
| **Brush abstraction** | `B4U/Styles/Tokens/{Dark,Light,HighContrast}Overrides.axaml` | ~35 `AppBrush.*` aliases per theme variant, pointing to Semi tokens |
| **Variable overrides** | `B4U/Styles/Variables.axaml` | Redefines Semi sizing/spacing/font tokens with B4U-specific values |
| **Brush resolver** | `B4U/Common/ThemeResourceResolver.cs` | `ResolveBrush(key, fallback)` for C# code-behind lookups |
| **Migration plan** | `docfx/articles/development/ui-resource-migration-plan.md` | Tracks file-by-file migration; Sections 1, 2, 6 complete |
| **Typography doc** | `docfx/articles/development/typography.md` | Font-size token usage guide |

### What's still leaking (raw counts, feature code only — excludes `Styles/` and `Tokens/`)

| Token family | Files | Occurrences | Examples |
|--------------|-------|-------------|----------|
| Raw `mdi-*` literals | 4 exempt + ~6 data-registry | ~~320~~ → ~10 | ✅ **Phase 4 complete** — migrated to `AppIcon.*` / `AppIconKeys.*` |
| `SemiColor*` brushes | ~45 | ~350 | `{DynamicResource SemiColorSuccess}`, `SemiColorBorder` |
| `SemiGrey/Blue/Green/Orange/Red/Violet/Teal*` palette | ~30 | ~150 | `{DynamicResource SemiGrey6}`, `SemiBlue5` |
| `SemiFontSize*` | 0 feature / 6 exempt | ~~400~~ → 0 | ✅ **Phase 3 complete** — migrated to `AppVar.FontSize.*` |
| `SemiSpacing*` / `SemiThickness*` | 0 feature / 2 exempt | 0 | ✅ No feature-code usages found |
| `SemiBorderRadius*` | 0 feature / 2 exempt | 0 | ✅ No feature-code usages found |
| `SemiWidth*` / `SemiHeight*` | 0 feature / 2 exempt | 0 | ✅ No feature-code usages found |
| `SemiFontWeight*` | 0 feature / 3 exempt | 0 | ✅ No feature-code usages found |

**Total: ~1,520 raw Semi/mdi references in feature code that should go through app-owned keys.**

---

## Target Architecture

All feature code (Views, ViewModels, Converters, Services, Controls, Behaviors) references **only** app-owned semantic keys:

```
Feature Code
    │
    ├── {DynamicResource AppIcon.*}          → icon glyph strings
    ├── {DynamicResource AppBrush.*}         → theme-aware brushes
    ├── {DynamicResource AppVar.*}           → sizing, spacing, corner radius, font tokens
    │
    └── C# code uses:
        ├── AppIconKeys.*                    → icon key constants
        ├── AppBrushKeys.*                   → brush key constants (NEW)
        ├── AppVarKeys.*                     → variable key constants (NEW)
        └── ThemeResourceResolver.ResolveBrush("AppBrush.*", fallback)
```

The app-owned keys are defined in abstraction dictionaries that internally delegate to Semi.Avalonia tokens (or any future provider). **Only the abstraction dictionaries and `Variables.axaml` may reference `Semi*` or `mdi-*` tokens.**

### Resource Key Naming Convention

| Prefix | Type | Examples |
|--------|------|----------|
| `AppIcon.{Category}.{Name}` | `x:String` | `AppIcon.Action.Save`, `AppIcon.Tool.History` |
| `AppBrush.{Category}.{Name}` | `SolidColorBrush` / `StaticResource` alias | `AppBrush.Success`, `AppBrush.Text.Primary` |
| `AppVar.FontSize.{Scale}` | `x:Double` | `AppVar.FontSize.Regular`, `AppVar.FontSize.Header3` |
| `AppVar.Spacing.{Scale}` | `x:Double` | `AppVar.Spacing.Tight`, `AppVar.Spacing.Base` |
| `AppVar.Thickness.{Scale}` | `Thickness` | `AppVar.Thickness.Tight`, `AppVar.Thickness.Base` |
| `AppVar.BorderRadius.{Scale}` | `CornerRadius` | `AppVar.BorderRadius.Small`, `AppVar.BorderRadius.Full` |
| `AppVar.IconSize.{Scale}` | `x:Double` | `AppVar.IconSize.Small`, `AppVar.IconSize.Large` |
| `AppVar.ControlHeight.{Scale}` | `x:Double` | `AppVar.ControlHeight.Default`, `AppVar.ControlHeight.Large` |
| `AppVar.FontWeight.{Weight}` | `FontWeight` | `AppVar.FontWeight.Regular`, `AppVar.FontWeight.Bold` |

### File Layout

```
B4U/Styles/
├── AppIconResources.axaml          (exists — icon glyph strings)
├── AppVariableResources.axaml      (NEW — AppVar.* aliases for Semi layout tokens)
├── Variables.axaml                 (exists — Semi token value overrides, INTERNAL)
├── SemiOverrides.axaml             (exists — theme loading, INTERNAL)
├── CompactMode.axaml               (exists — needs migration to AppVar.*)
├── Tokens/
│   ├── DarkOverrides.axaml         (exists — AppBrush.* aliases, INTERNAL)
│   ├── LightOverrides.axaml        (exists — AppBrush.* aliases, INTERNAL)
│   └── HighContrastOverrides.axaml (exists — AppBrush.* aliases, INTERNAL)
└── Controls/                       (exists — control theme overrides, INTERNAL)

B4U/Common/
├── AppIconKeys.cs                  (exists — icon key constants)
├── AppBrushKeys.cs                 (NEW — brush key constants)
├── AppVarKeys.cs                   (NEW — variable key constants)
└── ThemeResourceResolver.cs        (exists — runtime brush/double resolver)
```

---

## Migration Phases

### Phase 0: Create Abstraction Infrastructure (prerequisite)

**New files to create:**

1. **`B4U/Styles/AppVariableResources.axaml`** — Maps `AppVar.*` keys to existing `Semi*` tokens:
   ```xml
   <ResourceDictionary>
       <!-- Font sizes -->
       <StaticResource x:Key="AppVar.FontSize.Small" ResourceKey="SemiFontSizeSmall" />
       <StaticResource x:Key="AppVar.FontSize.Regular" ResourceKey="SemiFontSizeRegular" />
       <StaticResource x:Key="AppVar.FontSize.H6" ResourceKey="SemiFontSizeHeader6" />
       ...
       <!-- Spacing -->
       <StaticResource x:Key="AppVar.Spacing.None" ResourceKey="SemiSpacingNone" />
       <StaticResource x:Key="AppVar.Spacing.Tight" ResourceKey="SemiSpacingTight" />
       ...
       <!-- Border radius -->
       <StaticResource x:Key="AppVar.BorderRadius.Small" ResourceKey="SemiBorderRadiusSmall" />
       ...
       <!-- Icon sizes -->
       <StaticResource x:Key="AppVar.IconSize.ExtraSmall" ResourceKey="SemiWidthIconExtraSmall" />
       ...
   </ResourceDictionary>
   ```

2. **`B4U/Common/AppBrushKeys.cs`** — String constants for all `AppBrush.*` keys:
   ```csharp
   public static class AppBrushKeys
   {
       public const string SurfaceBase = "AppBrush.Surface.Base";
       public const string Success = "AppBrush.Success";
       public const string Danger = "AppBrush.Danger";
       ...
   }
   ```

3. **`B4U/Common/AppVarKeys.cs`** — String constants for all `AppVar.*` keys:
   ```csharp
   public static class AppVarKeys
   {
       public const string FontSizeRegular = "AppVar.FontSize.Regular";
       public const string SpacingTight = "AppVar.Spacing.Tight";
       ...
   }
   ```

4. **Register `AppVariableResources.axaml`** in `App.axaml` `MergedDictionaries` alongside `AppIconResources.axaml`.

5. **Update `App.axaml.cs` font scaling** to also write scaled values to `AppVar.FontSize.*` keys (dual-write for backward compatibility during migration).

**Exit criteria:** All `AppVar.*`, `AppBrush.*` key constants exist. New XAML can immediately use them. Existing code continues working unchanged.

### Phase 1: Icons — Eliminate remaining raw `mdi-*` (~55 files)

Continue the work started in `ui-resource-migration-plan.md` Sections 3–5.

| Batch | Scope | Est. files |
|-------|-------|-----------|
| 1a | Tool/Dialog ViewModels — default icon strings | 15 |
| 1b | Converters (`DepotTreeItemConverters`, `WorkspaceTreeItemConverters`, `FileConverters`, `TaskStateConverters`) | 4 |
| 1c | High-traffic tool views (Nav, Pending, History, Resolve, CommandLog, Bookmark, Workspaces, Users) | 10 |
| 1d | Dialog views (all `Views/Dialogs/*.axaml`) | 12 |
| 1e | Code Review views + controls | 5 |
| 1f | Remaining (MergeCopy, CodeEditor, DiffDocument, misc) | 9 |

**Rules:**
- Every `mdi-*` literal replaced with `{DynamicResource AppIcon.*}` in XAML or `AppIconKeys.*` in C#.
- If no semantic key exists, add it to `AppIconResources.axaml` **and** `AppIconKeys.cs`.
- Models with user-persisted icon fields (`Bookmark.cs`, `LayoutDefinition.cs`, `ExternalToolDefinition.cs`) keep accepting raw values for backward compat but default values become `AppIconKeys.*` references.

### Phase 2: Brushes — Eliminate remaining raw `SemiColor*/SemiGrey*/SemiBlue*` etc. (~45 files)

| Batch | Scope | Est. files |
|-------|-------|-----------|
| 2a | Code Review views + controls (biggest offenders: `CodeReviewDocumentView` 132 hits, `CommentThreadControl` 44 hits) | 4 |
| 2b | High-traffic tool views (Pending, Resolve, Nav, History, ChangeDetails, CommandLog) | 8 |
| 2c | Dialog views | 12 |
| 2d | Controls (`FlatFileGridControl`, `CodeEditorToolBar`, `SplashScreen`, `PendingChangelistSelector`) | 4 |
| 2e | Remaining views (ToolSwitcher, Progress, MainWindow, DiffDocument, DiffCommentDrawer) | 6 |
| 2f | C# code-behind and services | 5 |

**Rules:**
- Every `SemiColor*`, `SemiGrey*`, `SemiBlue*`, `SemiGreen*`, `SemiOrange*`, `SemiRed*`, `SemiViolet*`, `SemiTeal*` replaced with `{DynamicResource AppBrush.*}` in XAML or `ThemeResourceResolver.ResolveBrush(AppBrushKeys.*, fallback)` in C#.
- If no semantic brush exists, add it to **all three** override files (`DarkOverrides`, `LightOverrides`, `HighContrastOverrides`) **and** `AppBrushKeys.cs`.
- When adding a new brush, pick a semantic name describing its *purpose* not its color (e.g., `AppBrush.Review.Approved` not `AppBrush.Green`).

### Phase 3: Layout Variables — ✅ COMPLETE (2026-04-29)

All `SemiFontSize*`, `SemiSpacing*`, `SemiThickness*`, `SemiBorderRadius*`, `SemiWidth*`, `SemiHeight*`, `SemiFontWeight*` tokens have been migrated from feature code to `AppVar.*` equivalents.

**What was done:**
- **SemiFontSize***: Migrated ~40 AXAML files + 7 C# files (ViewModels, Services, Behaviors) to `{DynamicResource AppVar.FontSize.*}` / `AppVarKeys.FontSize*`.
- **Other Semi layout tokens** (`SemiSpacing*`, `SemiThickness*`, `SemiBorderRadius*`, `SemiWidth*`, `SemiHeight*`, `SemiFontWeight*`): Audited — zero non-exempt usages found in feature code.
- **Font scaling dual-write**: `App.axaml.cs` `ApplyFontScale()` now writes scaled values to both `Semi*` keys (for Semi control themes) AND `AppVar.FontSize.*` keys (for feature code `DynamicResource` bindings).

**Remaining Semi layout references are exclusively in exempt files:**
`Variables.axaml`, `AppVariableResources.axaml`, `App.axaml`, `App.axaml.cs`, `CompactMode.axaml`, `DockStyles.axaml`, `Styles/Controls/*.axaml`.

### Phase 4: Validation and Cleanup

1. Run grep audit:
   ```powershell
   # Should return ZERO matches outside Styles/ and Tokens/
   rg --files-with-matches --glob "!B4U/Styles/**" "mdi-[a-zA-Z]" B4U/
   rg --files-with-matches --glob "!B4U/Styles/**" --glob "!B4U/Styles/Tokens/**" "Semi(Color|Blue|Green|Orange|Red|Grey|Violet|Teal|White|FontSize|Spacing|Thickness|BorderRadius|Width|Height|FontWeight)" B4U/
   ```

2. Visual regression test: Dark, Light, and one HighContrast theme.
3. Run full test suite: `dotnet test --filter "Category!=Functional"`.
4. Update `docfx/articles/development/ui-resource-migration-plan.md` to mark all sections complete.

---

## Files That Are Exempt (Semi references allowed)

These files are the **abstraction boundary** — they are the *only* places `Semi*` and `mdi-*` tokens should appear:

| File | Reason |
|------|--------|
| `B4U/Styles/AppIconResources.axaml` | Maps `AppIcon.*` → `mdi-*` |
| `B4U/Styles/AppVariableResources.axaml` (NEW) | Maps `AppVar.*` → `Semi*` layout tokens |
| `B4U/Styles/Variables.axaml` | Overrides Semi's default sizing values |
| `B4U/Styles/Tokens/DarkOverrides.axaml` | Maps `AppBrush.*` → `Semi*` for dark theme |
| `B4U/Styles/Tokens/LightOverrides.axaml` | Maps `AppBrush.*` → `Semi*` for light theme |
| `B4U/Styles/Tokens/HighContrastOverrides.axaml` | Maps `AppBrush.*` → `Semi*` for HC themes |
| `B4U/Styles/SemiOverrides.axaml` | Loads Semi base resources |
| `B4U/Styles/Controls/*.axaml` | Control theme overrides (must reference Semi tokens for `ControlTheme` TemplateBindings) |
| `B4U/Styles/Schemes/*.axaml` | Theme scheme loaders |
| `B4U/Styles/Dock/DockStyles.axaml` | Dock framework integration |
| `B4U/App.axaml` | Theme/style loading + font scaling root selectors |
| `B4U/App.axaml.cs` | Font scaling logic (writes to `Semi*` keys for control themes) |

---

## Markdown Renderer Theme Bridge

`LiveMarkdown.Avalonia` uses package-owned resource keys such as `ForegroundColor`, `CardBackgroundColor`, and `SecondaryCardBackgroundColor` rather than B4U's `AppBrush.*` brush aliases. B4U overrides those package keys centrally in `B4U/Styles/Controls/Markdown.axaml`, loaded after `LiveMarkdown.Avalonia/Styles.axaml`.

The renderer's code-block syntax theme is selected by `B4U/Behaviors/MarkdownThemeBehavior.cs`, which applies `LightPlus` for light/desert themes and `DarkPlus` for dark/aquatic/dusk/night sky themes. Feature views should not set `CodeBlockColorTheme` directly unless they have a specific local requirement.

---

## Control Theme Overrides

Control-specific visual fixes live under `B4U/Styles/Controls/` and are loaded from `B4U/App.axaml` after Semi resources. Overrides should keep control templates based on the active Semi/Fluent theme when possible, then set app-owned semantic resources.

Current conventions:

- `Separator` uses `AppBrush.Separator` through `B4U/Styles/Controls/Separator.axaml`.
- Dark theme defines `AppBrush.Separator` as a stronger divider color so plain `<Separator />` remains visible against dark surfaces.
- Light and high-contrast themes alias `AppBrush.Separator` to their existing visible border resources.

---

## Agent Rules (Critical)

These rules must be enforced in `AGENTS.md` to prevent agents from re-introducing raw Semi/mdi references:

### Icons
- **NEVER** use raw `mdi-*`, `fa-*`, or any icon-provider literal in feature code.
- **ALWAYS** use `{DynamicResource AppIcon.*}` in XAML and `AppIconKeys.*` in C#.
- If the needed icon key doesn't exist, **add it** to `AppIconResources.axaml` and `AppIconKeys.cs` before using it.

### Brushes
- **NEVER** use `SemiColor*`, `SemiGrey*`, `SemiBlue*`, `SemiGreen*`, `SemiOrange*`, `SemiRed*`, `SemiViolet*`, `SemiTeal*`, or any other `Semi*` brush/color token in feature code.
- **ALWAYS** use `{DynamicResource AppBrush.*}` in XAML and `AppBrushKeys.*` + `ThemeResourceResolver` in C#.
- If the needed brush key doesn't exist, **add it** to all three `Tokens/*Overrides.axaml` files and `AppBrushKeys.cs`.

### Layout Variables (font sizes, spacing, corner radius, icon sizes)
- **NEVER** use `SemiFontSize*`, `SemiSpacing*`, `SemiThickness*`, `SemiBorderRadius*`, `SemiWidth*`, `SemiHeight*`, or `SemiFontWeight*` in feature code.
- **ALWAYS** use `{DynamicResource AppVar.*}` in XAML and `AppVarKeys.*` + `ThemeResourceResolver.ResolveDouble` in C#.
- If the needed variable key doesn't exist, **add it** to `AppVariableResources.axaml` and `AppVarKeys.cs`.
- **Exception:** `App.axaml` global style selectors and `App.axaml.cs` font scaling logic may use `Semi*` keys directly because they write to both Semi and AppVar namespaces.

### Hardcoded Values
- **NEVER** use hardcoded numeric `FontSize`, `Margin`/`Padding` pixel values, or `CornerRadius` in feature XAML unless there is a documented exception. Always use the appropriate `AppVar.*` token.
- Documented exceptions: one-off pixel adjustments for pixel-perfect alignment where a token would be misleading (must include a XAML comment explaining why).

### Adding New Keys
When adding a new `AppIcon.*`, `AppBrush.*`, or `AppVar.*` key:
1. Name it by **semantic purpose**, not by its visual value (e.g., `AppBrush.Review.Approved` not `AppBrush.Green5`).
2. Add the XAML resource key in the appropriate dictionary.
3. Add the matching C# constant in the corresponding `*Keys.cs` file.
4. For brushes, add the alias in **all three** theme override files.

### Reference Files

| What you need | Where to look |
|---------------|---------------|
| Available icon keys | `B4U/Styles/AppIconResources.axaml` and `B4U/Common/AppIconKeys.cs` |
| Available brush keys | `B4U/Styles/Tokens/DarkOverrides.axaml` (AppBrush section) and `B4U/Common/AppBrushKeys.cs` |
| Available variable keys | `B4U/Styles/AppVariableResources.axaml` and `B4U/Common/AppVarKeys.cs` |
| Typography guide | `docfx/articles/development/typography.md` |
| Migration progress | `docfx/articles/development/ui-resource-migration-plan.md` |

---

## Relationship to Other Documents

- **`docfx/articles/development/ui-resource-migration-plan.md`** — Tracks per-file migration status (sections 1–6). This planning doc defines the *strategy*; that doc tracks *execution*.
- **`docfx/articles/development/typography.md`** — Font token usage guide. Phase 3 will update it to reference `AppVar.FontSize.*` instead of `SemiFontSize*`.
- **`docfx/articles/planning/semi-avalonia-page-scheme-migration.md`** — Separate concern (control migration to page scheme). Orthogonal to this resource abstraction effort.
- **`AGENTS.md`** — Will be updated with the agent rules from this document (Section "Agent Rules" above).
