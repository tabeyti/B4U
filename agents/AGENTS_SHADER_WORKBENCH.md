# B4U Agent Guide: Shader Workbench

Load this file for changes under `src/B4U.ShaderWorkbench/`, GLSL files under the repository-level `shaders/` workspace, top-bar shader promotion, preset export, or shader-workbench tests. Also load `AGENTS_UI.md`, `AGENTS_CONFIGURATION_LOGGING.md`, and `AGENTS_TESTING_BUILD.md` when their areas are touched.

## Purpose And Boundaries

`B4U.ShaderWorkbench` is a companion Avalonia application for iterating on repository GLSL before promoting a shader through B4U's generated production pipeline. It uses B4U.UI resources and Skia runtime effects, but it does not reference the main B4U application.

The workbench is a validation and handoff tool. Exported `.b4u-preset.json` files are specifications; B4U does not load them at runtime and export must not silently modify production settings or controls.

## Locate The Moving Parts

| Concern | File |
| --- | --- |
| Main layout and bindings | `src/B4U.ShaderWorkbench/MainWindow.axaml` |
| Selection, editing, commands, export state | `src/B4U.ShaderWorkbench/MainWindowViewModel.cs` |
| Runtime-effect compilation and drawing | `src/B4U.ShaderWorkbench/ShaderPreviewControl.cs` |
| Shared GLSL-to-SkSL adaptation and uniform discovery | `src/B4U.Shaders/ShaderSourceAdapter.cs` |
| Workbench compatibility facade | `src/B4U.ShaderWorkbench/ShaderSourceAdapter.cs` |
| Generated shader contracts | `src/B4U.Shaders/ShaderDefinition.cs` |
| Incremental production generator | `src/B4U.ShaderGenerator/ShaderDefinitionGenerator.cs` |
| Shared production runtime host | `src/B4U/Controls/RuntimeShaderBackground.cs` |
| AvaloniaEdit/TextMate integration | `src/B4U.ShaderWorkbench/ShaderCodeEditor.axaml(.cs)` |
| Theme switching | `src/B4U.ShaderWorkbench/WorkbenchTheme.cs` |
| Preset serialization and reveal action | `src/B4U.ShaderWorkbench/ShaderPresetExporter.cs` |
| Persistent logs | `src/B4U.ShaderWorkbench/WorkbenchLogging.cs` |
| Tests | `src/B4U.Tests/ShaderSourceAdapterTests.cs` |
| User documentation | `docs/src/content/docs/features/shader-workbench.md` |
| Pipeline architecture and promotion contract | `docs/src/content/docs/features/shader-pipeline.md` |

## Efficient Navigation And Change Boundaries

- Start with `rg --files shaders B4U.ShaderWorkbench B4U.Shaders B4U.ShaderGenerator B4U.Tests` and limit content searches to those paths; exclude `bin`, `obj`, `.scratch`, and generated editor assets.
- Uniform editor changes normally stay within `src/B4U.ShaderWorkbench/MainWindow.axaml`, `ShaderUniformViewModel.cs`, `MainWindowViewModel.cs`, and the shared parser in `src/B4U.Shaders/ShaderSourceAdapter.cs`.
- Production shader changes cross these explicit boundaries: `shaders/<name>.glsl`, the corresponding `src/B4U/B4U.csproj` `AdditionalFiles` entry, `src/B4U/Controls/RuntimeShaderBackground.cs`, `src/B4U/ViewModels/Dialogs/SettingsDialogViewModel.Animation.cs`, and `src/B4U.Tests/ShaderSourceAdapterTests.cs`.
- When removing a legacy background or control, search its exact type name, enum member (`TopBarAnimationPattern.<Name>`), and any dedicated settings property separately. This finds runtime, settings, view, and test references without scanning unrelated generated files.
- Use `rg -l "<ExactTypeName>|TopBarAnimationPattern\\.<Name>" B4U B4U.Tests docs` for dependency discovery, then inspect only the matched files.

## Shader Contract

- Canonical authoring assets live directly under the repository-level `shaders/*.glsl`; the workbench discovers that directory at startup.
- Prefer Shadertoy-style `mainImage(out vec4, in vec2)`. The adapter strips WebGL precision/preprocessor wrappers and generates the SkSL `main` entry point.
- `u_time`, `u_resolution`, `u_mouse`, and `u_b4u_theme_luminance` are engine-managed. Theme luminance selects contrast behavior without shader-specific theme names.
- Theme colors are engine-managed. Supported contracts include `u_background_color`, `u_low_color`, `u_mid_color`, `u_high_color`, `u_palette_0` through `u_palette_4`, and their `u_b4u_*` compatibility forms.
- Top-bar effects should return `u_background_color` exactly outside visible geometry and mix their effect color over it. Do not rely on transparent output from Avalonia custom drawing or manufacture a darker/lighter opaque backdrop.
- Editable numeric values must be declared as `uniform float`, `vec2`, `vec3`, or `vec4`. Use canonical same-line metadata: `// default(0.4); range(0.0, 2.0); group(Motion); description`. Vector defaults use `default(vec3(...))`; one range and group apply to every component. Missing or blank groups use `General`. Legacy `~0.4` parsing exists only for compatibility.
- Do not rely on inferred slider bounds for a production candidate. Missing ranges use `max(2, abs(default) * 4)` and are labeled `(inferred)` in the UI. Author explicit ranges and keep defaults inside them.
- Fixed SkSL loop bounds are safer than uniform loop bounds. Use a compile-time maximum and break on the live uniform when iteration count must be tweakable.
- Avoid per-frame allocations, effect recompilation, and UI work. Compilation is debounced; only the visible preview should animate.
- Treat `SKRuntimeEffect` lifetime as render-operation state. Preserve the reference-counted lifetime pattern when changing compilation or shader switching.

## Theme Contract

Use the same semantic resources as production:

- Base: `AppBrush.Surface.AppPrimary`
- Palette: `AppBrush.Surface.AppPrimary.Palette0` through `Palette4`

Do not hardcode a theme-specific palette into a candidate intended for B4U. A shader may expose a numeric theme-mix strength, but actual colors remain engine-managed and must not appear as editable workbench uniforms.

## Export And Production Promotion

`Export handoff` writes `<shader>.b4u-preset.json` beside the GLSL and returns the absolute path to the UI. Schema version 3 stores current value, source default, minimum, maximum, and group for each editable component. Increment `schemaVersion` when changing the JSON shape and add serializer tests. `sourceMatchesAsset` must expose unsaved-editor handoffs rather than silently saving.

For promotion, follow `docs/src/content/docs/features/shader-workbench.md`. The required production touchpoints are normally:

1. A `B4UShader` `AdditionalFile` entry plus a generated-definition mapping in `RuntimeShaderBackground`. Legacy effects may still use a dedicated control with embedded SkSL until migrated.
2. `TopBarAnimationPattern` and `TopBarAnimationSettings` defaults/ranges/clone support.
3. `SettingsDialogViewModel.Animation.cs` option, selection, restore, and persistence wiring.
4. `AnimationSettingsPageView.axaml` controls.
5. `HeaderStatusView.axaml` instantiation and bindings.
6. Tests and `top-bar-animation.md` documentation.

Use existing production controls as patterns. Do not make B4U parse preset JSON at startup.

When adapting third-party or unattributed shader art, do not claim that renaming or parameter changes make it original. Change the geometry, repetition, deformation, lighting, and composition substantially; preserve known attribution; and escalate unclear licensing for a human decision. The workbench is not a legal clearance tool.

## Diagnostics And Validation

Logs are under `%USERPROFILE%\.b4u\shader-workbench\logs`. Log shader path, source length, compile outcome, export path, and exceptions; never log every frame.

Validate with:

```powershell
dotnet run --project src/B4U.ShaderWorkbench -- --validate
.\scripts\b4u.ps1 -Task Test -Filter "FullyQualifiedName~ShaderSourceAdapterTests|FullyQualifiedName~TopBarAnimationSettingsTests"
```

Use `scripts\b4u.ps1` for repository builds/tests and keep build output in `.scratch` as described by `AGENTS_TESTING_BUILD.md`.
