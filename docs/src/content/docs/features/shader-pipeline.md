---
title: Shader Production Pipeline
description: Architecture, contracts, generation, runtime hosting, and promotion workflow for B4U shaders.
---

The shader production pipeline turns repository GLSL into a generated, theme-aware Skia runtime effect without copying shader source into a control or loading authoring files at runtime. GLSL remains the canonical source. The Shader Workbench and B4U production application share the same adapter contract, while an incremental source generator embeds the adapted SkSL and uniform metadata into B4U during compilation.

All six canonical workspace shaders now use the generated path: Ribbon, Ethereal, Flagellum Void, Flipping Glass, Groovy Seizure, and Vanity. Flow Canvas is no longer selectable or rendered; its old persisted enum value is retained only for compatibility and routes to Ribbon. The retired Ribbon, Ethereal, and Flipping Glass controls remain in source temporarily as rollback references but are no longer instantiated by the header or settings preview.

## Architectural Decision

B4U authors shaders in a deliberately constrained GLSL dialect rather than writing SkSL directly.

This preserves:

- Familiar GLSL and Shadertoy-style authoring.
- GLSL syntax highlighting and portability to shader prototyping tools.
- One canonical asset for editing, review, defaults, ranges, and descriptions.
- Production-faithful previewing because the workbench adapts and compiles through `SKRuntimeEffect`.

SkSL remains the production execution language. It is generated during the C# build and compiled by Skia when the selected runtime shader is activated. B4U does not attempt to persist backend-specific compiled shader bytecode.

### Why `shaders/` is repository-level

Canonical shaders are not owned by the B4U application project: the workbench edits them, the generator reads them, tests compile them, and B4U consumes only generated output. Keeping them under `B4U/Assets` also caused the application's broad Avalonia resource glob to package authoring GLSL and handoff files unnecessarily.

They also do not belong inside `B4U.Shaders`. That project is a code-only, runtime-neutral library containing the shared language contract and parser; making it own mutable workbench documents would blur the assembly boundary.

The repository-level `shaders/` workspace therefore provides:

- Neutral ownership across every consumer.
- Direct workbench editing without treating source documents as runtime resources.
- Presets beside their matching canonical sources.
- A stable path for generator `AdditionalFiles`, tests, validation, and documentation.
- Room for future non-top-bar shader consumers without moving the assets again.

## System Overview

```mermaid
flowchart LR
    GLSL["shaders/*.glsl<br/>canonical source"]
    Preset["*.b4u-preset.json<br/>review handoff only"]
    Adapter["B4U.Shaders<br/>shared adapter + metadata parser"]
    Workbench["B4U.ShaderWorkbench<br/>edit, preview, tune, export"]
    Generator["B4U.ShaderGenerator<br/>incremental source generator"]
    Generated["Generated C#<br/>SkSL + ShaderDefinition"]
    Settings["TopBarAnimationSettings<br/>persisted uniform map"]
    Host["RuntimeShaderBackground<br/>effect + lifecycle + bindings"]
    Skia["SKRuntimeEffect<br/>production rendering"]

    GLSL --> Adapter
    Adapter --> Workbench
    Workbench --> Preset
    GLSL --> Generator
    Adapter -. shared source contract .-> Generator
    Generator --> Generated
    Generated --> Host
    Settings --> Host
    Host --> Skia
    Preset -. never loaded at runtime .-> Generated
```

The dotted preset relationship represents human promotion: tuned values are reviewed and deliberately promoted into canonical defaults or persisted settings behavior. The generator does not parse handoff JSON.

## Project Boundaries

| Project or area | Responsibility | Must not do |
| --- | --- | --- |
| `shaders/` | Repository-level authoring workspace for canonical GLSL and optional handoff JSON | Be packaged as B4U runtime resources or contain a second production SkSL copy |
| `B4U.Shaders` | Own shared GLSL adaptation, uniform parsing, and runtime-neutral contracts | Reference Avalonia, Skia, the workbench, or B4U presentation types |
| `B4U.ShaderGenerator` | Read opted-in GLSL `AdditionalFiles` and emit C# definitions and diagnostics | Load files at B4U runtime or own UI policy |
| `B4U.ShaderWorkbench` | Discover/edit GLSL, preview adapted SkSL, tune uniforms, and export handoffs | Reference B4U proper or modify production settings during export |
| `B4U/Controls/RuntimeShaderBackground.cs` | Compile the selected generated source, bind engine/settings uniforms, and render safely | Parse GLSL comments or handoff JSON |
| `TopBarAnimationSettings` | Persist selected pattern and generated uniform overrides | Contain one property per generated uniform |
| Settings dialog | Present generated descriptors and stage live values | Discover uniforms with reflection |

## Canonical GLSL Contract

### Entry point

Prefer a Shadertoy-style entry point:

```glsl
uniform vec2 u_resolution;
uniform float u_time;

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    fragColor = vec4(fragCoord / u_resolution, sin(u_time), 1.0);
}
```

The adapter generates the SkSL runtime-effect entry point:

```glsl
vec4 main(vec2 fragCoord) {
    vec4 color;
    mainImage(color, fragCoord);
    return color;
}
```

Direct legacy `void main()` shaders are also adapted, including `gl_FragCoord` and `gl_FragColor`, but `mainImage` is the preferred production contract.

### Supported adaptation

The shared adapter currently performs these deterministic transformations:

- Removes supported WebGL precision and preprocessor wrapper lines.
- Expands object-like `#define` macros.
- Removes the WebGL `main` wrapper when `mainImage` exists.
- Converts `texture2D(...)` to `texture(...)`.
- Replaces supported `fwidth(...)` calls with a resolution-derived approximation.
- Maps conventional fragment coordinates and color output to the SkSL entry point.
- Injects compatibility theme bindings for older B4U shader conventions.

This is a constrained source adapter, not a complete GLSL compiler or preprocessor. New syntax must be covered by adapter tests before becoming part of the contract.

### Editable uniforms

Editable numeric uniforms may be `float`, `vec2`, `vec3`, or `vec4`. Production candidates require canonical same-line metadata:

```glsl
uniform float u_speed; // default(0.4); range(0.0, 2.0); group(Motion); overall time scale
uniform vec3 u_tint;   // default(vec3(1.0, 0.7, 1.4)); range(0.0, 2.0); group(Tone); RGB tint weights
```

The metadata contract is:

| Token | Meaning |
| --- | --- |
| `default(...)` | Value used by workbench reload and production when no override is persisted |
| `range(min, max)` | Workbench and production UI bounds; the default must be inside the range |
| `group(name)` | Source-ordered UI section; missing or blank values use `General` |
| Remaining comment | User-facing description emitted into the generated descriptor |
| `rounded` or `whole number` in description | Marks the component as integral for production slider snapping |

Vectors generate one descriptor per component using `.x`, `.y`, `.z`, and `.w` settings keys. A single authored range and group apply to every component.

The workbench retains legacy `~value` parsing for old assets, but generated production shaders must use explicit `default(...)` and `range(...)` metadata. Generator diagnostics make missing metadata a build error.

### Engine-managed uniforms

The runtime owns time, dimensions, interaction inputs, theme colors, and `u_b4u_theme_luminance`. They do not appear in the editable settings collection. Theme luminance is the normalized relative luminance of `AppBrush.Surface.AppPrimary`; shaders use it to choose a contrasting palette accent without hardcoding a named theme.

Top-bar shaders render an opaque result because Avalonia may execute custom drawing through an intermediate surface. Outside visible effect geometry they must reproduce `u_background_color` exactly; deriving a darker or lighter backdrop creates seams and breaks scheme fidelity. Effect coverage is represented by mixing the effect color over that semantic background inside the shader.

| Role | Supported names |
| --- | --- |
| Time | `u_time`, `iTime` |
| Resolution | `u_resolution`, `iResolution` |
| Mouse compatibility | `u_mouse`, `iMouse` |
| Semantic colors | `u_background_color`, `u_low_color`, `u_mid_color`, `u_high_color` |
| Full palette | `u_palette_0` through `u_palette_4` |
| Compatibility palette | `u_b4u_background_color`, `u_b4u_palette_0` through `u_b4u_palette_4` |

Production colors resolve from `AppBrush.Surface.AppPrimary` and `AppBrush.Surface.AppPrimary.Palette0` through `Palette4`. Shader assets must not hardcode theme-specific production palettes.

### Loop and runtime-effect constraints

Skia runtime effects are stricter than general desktop GLSL. Use compile-time loop limits and break against a uniform-derived live count:

```glsl
const int MAX_SHEETS = 18;
float sheetCount = clamp(floor(u_sheet_count + 0.5), 2.0, float(MAX_SHEETS));
for (int index = 0; index < MAX_SHEETS; index++) {
    if (float(index) >= sheetCount) break;
    // ...
}
```

Avoid uniform loop bounds, unsupported sampler contracts, unbounded program growth, and source constructs not exercised by adapter compilation tests.

## Shared Adapter and Contracts

`B4U.Shaders` exposes three principal concepts:

- `ShaderSourceAdapter`: GLSL-to-SkSL adaptation and numeric uniform discovery.
- `ShaderDefinition`: stable ID, display name, generated SkSL, and uniform descriptors.
- `ShaderUniformDefinition`: component name, underlying uniform name, vector shape, default, bounds, description, and integral intent.

The workbench keeps a small `ShaderSourceAdapter` facade in its own namespace for compatibility with its existing ViewModels and tests. That facade delegates adaptation and parsing to `B4U.Shaders`; it is not a second implementation.

The generator compiles the shared adapter source into the analyzer assembly so Roslyn can load the analyzer without a separate runtime dependency. B4U proper and the workbench reference the `B4U.Shaders` assembly normally.

## Build-Time Generation

A production shader opts in through `B4U.csproj`:

```xml
<AdditionalFiles Include="..\shaders\flagellum-void.glsl"
                 B4UShader="true"
                 ShaderId="flagellum-void"
                 ShaderClassName="FlagellumVoidShader"
                 ShaderDisplayName="Flagellum Void" />
```

The identity metadata has different stability requirements:

| Metadata | Contract |
| --- | --- |
| `ShaderId` | Stable persistence identity. Changing it abandons existing user overrides unless migrated. |
| `ShaderClassName` | Generated C# identifier. May change with corresponding compile-time references. |
| `ShaderDisplayName` | User-facing label. Safe to revise. |

The generator emits a class in `B4U.Generated.Shaders` containing:

```csharp
public static class FlagellumVoidShader
{
    public const string Source = "...adapted SkSL...";
    public static readonly ShaderDefinition Definition = new(...);
}
```

Generated files live in compiler artifacts and are not committed. The application ships the generated string and descriptors; it does not need the GLSL or preset file to construct the runtime effect.

### Generator diagnostics

| ID | Severity | Meaning |
| --- | --- | --- |
| `B4USHADER001` | Error | An editable production uniform lacks `default(...)` |
| `B4USHADER002` | Error | An editable production uniform lacks a valid `range(...)` |

The generator validates authoring metadata and performs deterministic adaptation. It does not invoke native Skia inside the compiler. Actual SkSL acceptance is validated separately with `SKRuntimeEffect` tests and the workbench validator.

## Workbench Flow

```mermaid
sequenceDiagram
    participant Author
    participant Workbench
    participant Shared as B4U.Shaders
    participant Skia as SKRuntimeEffect
    participant Handoff as Preset JSON

    Author->>Workbench: Select or edit GLSL asset
    Workbench->>Shared: Parse uniforms and adapt source
    Shared-->>Workbench: SkSL + editable descriptors
    Workbench->>Skia: Compile adapted SkSL
    Skia-->>Workbench: Effect or compiler errors
    Author->>Workbench: Tune live values and theme
    Workbench->>Handoff: Export reviewed values and context
```

The workbench preview is production-faithful at the shader-language boundary because it uses the shared adapter and `SKRuntimeEffect`. It additionally supplies the same semantic B4U palette contract.

The handoff records review context and tuned values. It is deliberately not an installer:

- Export does not change the GLSL asset.
- Export does not change B4U settings or generated code.
- B4U never loads `.b4u-preset.json` at runtime.
- `sourceMatchesAsset` describes export-time state; renaming or editing later requires a new export or deliberate review.

For the current schema, production promotion means reviewing the handoff and making the intended source defaults authoritative. Flagellum Void's tuned handoff values were promoted into its GLSL `default(...)` metadata so workbench reload, first-run B4U behavior, and generated descriptors agree.

## Production Runtime

`RuntimeShaderBackground` is the shared Avalonia control for generated shaders.

```mermaid
stateDiagram-v2
    [*] --> Detached
    Detached --> InactivePattern: Attached and settings subscribed
    InactivePattern --> Active: Generated pattern selected and window active
    Active --> Paused: Window deactivated
    Paused --> Active: Window activated
    Active --> InactivePattern: Different pattern selected
    Paused --> InactivePattern: Different pattern selected
    InactivePattern --> Active: Generated pattern selected
    Active --> Detached: Visual detached
    Paused --> Detached: Visual detached
    InactivePattern --> Detached: Visual detached
```

When settings select a generated shader, the host:

1. Resolves the generated `ShaderDefinition` from the persisted pattern.
2. Compiles its generated SkSL with `SKRuntimeEffect.CreateShader`.
3. Builds a uniform snapshot from generated descriptors and persisted overrides.
4. Resolves the active semantic theme palette.
5. Starts the paused-aware animation clock and render invalidation timer.
6. Creates custom draw operations that bind only uniforms actually declared by the effect.

`GeneratedShaderCatalog` is the single application boundary that maps stable `TopBarAnimationPattern` values to generated definitions. Switching to the disabled pattern releases the host's effect reference and stops its timer; an old persisted Flow Canvas value is normalized to Ribbon. The effect is compiled only when its generated pattern becomes active.

### Effect ownership

Avalonia may retain a custom draw operation beyond the control's immediate `Render` call. The host therefore uses reference-counted effect ownership:

```mermaid
flowchart LR
    Host["Host reference"] --> Lifetime["EffectLifetime"]
    Operation1["Draw operation N"] --> Lifetime
    Operation2["Draw operation N+1"] --> Lifetime
    Lifetime --> Effect["SKRuntimeEffect"]
    Replace["Switch/detach"] -->|release host reference| Lifetime
    Dispose["Draw operation disposed"] -->|release operation reference| Lifetime
    Lifetime -->|reference count reaches zero| Final["Dispose effect"]
```

Do not replace this with unconditional disposal during pattern switching; a queued render operation may still need the old effect.

### Theme bindings

The host resolves colors using `AppBrushKeys` and `ThemeResourceResolver`, converts colors to normalized RGB arrays, and sets compatible uniform names only when declared. A theme change invalidates the cached palette and refreshes it on the next render.

### Activity throttling

The animation clock and timer stop while the containing window is inactive or the generated shader is not selected. The stopwatch resumes rather than jumping forward, preserving animation continuity without background invalidation work.

## Settings and Persistence

Generated shaders use a generic map instead of adding one C# property per uniform:

```text
<stable shader ID>/<uniform component display name>
```

Examples:

```text
flagellum-void/u_sheet_count
example-shader/u_tint.x
```

The persistence rules are:

- Missing keys fall back to the generated source default.
- Loaded and assigned values are clamped to generated bounds.
- Updates replace the dictionary through copy-on-write so ReactiveUI publishes one coherent change.
- Bulk settings updates publish one notification rather than one notification per uniform.
- `Clone()` deep-copies the dictionary for settings save/cancel snapshots.
- The dictionary is serialized with `TopBarAnimationSettings` in `usersettings.json`.

The settings dialog rebuilds `GeneratedShaderParameters` from the selected catalog definition and renders them through one compiled-binding `ItemsControl` template. Subscriptions are replaced when the pattern changes, so sliders continue to provide live preview without retaining obsolete parameter ViewModels. No reflection is used. All authored parameters are initially exposed; pruning the product surface can be added as separate promotion metadata without changing the adapter or runtime host.

`TopBarAnimationPattern` uses explicit persisted numeric values. Append new patterns with a new value; never reorder or renumber existing values without a settings migration.

## Adding Another Generated Shader

1. Add or finish the canonical shader under `shaders/<name>.glsl`.
2. Use the supported `mainImage` contract and engine-managed theme uniforms.
3. Give every editable numeric uniform an explicit default, range, and useful description.
4. Use fixed loop limits and verify expected cost at top-bar dimensions.
5. Open the shader in B4U.ShaderWorkbench and inspect every supported theme.
6. Export a handoff with `sourceMatchesAsset: true` and review tuned values.
7. Promote accepted tuned values into the canonical GLSL defaults when they should be first-run production values.
8. Add a `B4UShader` `AdditionalFile` entry with a permanent `ShaderId`.
9. Append a `TopBarAnimationPattern` value and add its user-facing option.
10. Map the pattern to the generated definition in `GeneratedShaderCatalog`.
11. Decide whether all generated parameters should be visible or whether product-facing exposure metadata is needed.
12. Add the generated shader to adapter metadata tests and add a direct `SKRuntimeEffect` compilation test for the generated definition.
13. Update the top-bar animation documentation and validate the candidate.

The shared host is already present in the header and settings preview. Do not add another XAML host instance for each new generated shader.

## Validation

Validate selected production candidates through the workbench adapter and real Skia compiler:

```powershell
dotnet run --project B4U.ShaderWorkbench -- --validate flagellum-void.glsl vanity.glsl
```

Validate every discoverable asset:

```powershell
dotnet run --project B4U.ShaderWorkbench -- --validate
```

The all-assets command intentionally reports experimental or legacy failures. Candidate-scoped validation is the appropriate promotion gate when unrelated assets are incomplete. A requested filename that does not exist exits with code `2`.

Run focused pipeline and settings tests through the repository build wrapper:

```powershell
.\scripts\b4u.ps1 -Task Test -Filter "FullyQualifiedName~ShaderSourceAdapterTests|FullyQualifiedName~TopBarAnimationSettingsTests"
```

The minimum generated-shader coverage is:

- Shared adapter transformation tests.
- Explicit metadata discovery tests.
- A generated definition identity and descriptor test.
- `SKRuntimeEffect.CreateShader` compilation of generated SkSL.
- Settings fallback, clamp, clone, and JSON round-trip behavior.
- UI/headless coverage when changing host lifecycle or settings templates.

## Troubleshooting

| Symptom | Likely cause | Check |
| --- | --- | --- |
| Generated class does not exist | Missing `B4UShader="true"`, compiler-visible metadata, or analyzer reference | `B4U.csproj` `AdditionalFiles` and generator `ProjectReference` |
| `B4USHADER001` | Editable uniform lacks canonical default metadata | Same-line comment after the declaration |
| `B4USHADER002` | Range is absent or invalid | `range(min, max)` with `min < max` |
| Workbench compiles but production test fails | Source or generated configuration is stale | Rebuild and compare the opted-in asset and generated definition test |
| Workbench and first-run B4U look different | Tuned handoff value was not promoted to source default | GLSL `default(...)` versus preset `value` |
| User tuning resets after restart | Shader ID or uniform name changed, or setting was never saved | Persisted `ShaderUniformValues` keys |
| Theme colors are wrong | Shader uses a hardcoded palette or unsupported uniform name | Engine-managed theme contract |
| Animation consumes work while hidden | Host activity/pattern state was bypassed | `UpdateAnimationState` and window subscriptions |
| Crash or disposal error after switching | Effect lifetime contract was broken | Host and custom operation reference releases |

## File Map

| Concern | Location |
| --- | --- |
| Shared contracts | `B4U.Shaders/ShaderDefinition.cs` |
| Canonical shader workspace | `shaders/` |
| Shared adapter/parser | `B4U.Shaders/ShaderSourceAdapter.cs` |
| Incremental generator | `B4U.ShaderGenerator/ShaderDefinitionGenerator.cs` |
| Generator registration and production assets | `B4U/B4U.csproj` |
| Runtime host | `B4U/Controls/RuntimeShaderBackground.cs` |
| Pattern-to-definition catalog | `B4U/Shaders/GeneratedShaderCatalog.cs` |
| Pattern and persisted uniform map | `B4U/Configuration/TopBarAnimationSettings.cs` |
| Generated settings ViewModels | `B4U/ViewModels/Dialogs/SettingsDialogViewModel.Animation.cs` |
| Generic settings template | `B4U/Views/Dialogs/Settings/AnimationSettingsPageView.axaml` |
| Header host | `B4U/Views/HeaderStatusView.axaml` |
| Workbench facade | `B4U.ShaderWorkbench/ShaderSourceAdapter.cs` |
| Workbench preview | `B4U.ShaderWorkbench/ShaderPreviewControl.cs` |
| Candidate validator | `B4U.ShaderWorkbench/Program.cs` |
| Pipeline tests | `B4U.Tests/ShaderSourceAdapterTests.cs`, `B4U.Tests/TopBarAnimationSettingsTests.cs` |
| Workspace overview | `shaders/README.md` |

## Non-Goals

The pipeline does not currently:

- Parse or install handoff JSON at runtime.
- Generate `TopBarAnimationPattern` entries or product copy automatically.
- Decide which authoring uniforms are appropriate for end users.
- Precompile portable GPU bytecode.
- Replace Skia compilation tests with generator-only validation.
- Generate migration code for a legacy control's strongly typed persisted uniform properties.

## Current Migration State

| Pattern | Runtime path | Settings path |
| --- | --- | --- |
| Ribbon | Generated `BgRibbonShader` through shared host | Generated descriptors |
| Ethereal | Generated `EtherealShader` through shared host | Generated descriptors |
| Flipping Glass | Generated `FlippingGlassShader` through shared host | Generated descriptors |
| Flagellum Void | Generated `FlagellumVoidShader` through shared host | Generated descriptors |
| Groovy Seizure | Generated `GroovySeizureShader` through shared host | Generated descriptors |
| Vanity | Generated `VanityShader` through shared host | Generated descriptors |
| Flow Canvas | Legacy serialized value normalized to Ribbon | No live settings entry |

Explicit enum values preserve existing serialized patterns; Groovy Seizure and Vanity append values `6` and `7`. The removed Flow Canvas value and the three retired generated-pattern controls are retained only as compatibility/rollback data, while the live UI and renderer use generated descriptor values.

These boundaries keep generation deterministic while leaving product naming, exposure, migration, performance review, and licensing decisions explicit.
