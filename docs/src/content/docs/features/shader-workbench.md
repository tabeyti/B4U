---
title: Shader Workbench
description: Iterate on top-bar shaders against production-faithful B4U chrome.
---

`B4U.ShaderWorkbench` is a companion Avalonia application for vetting and tuning fragment shaders before integrating them into B4U proper. It reads every `.glsl` file in the repository-level `shaders/` workspace, compiles edits live through Skia runtime effects, discovers scalar uniforms, and renders at the same short, wide dimensions and over the same semantic theme surfaces as the real header.

Uniform values can be entered directly in validated numeric text fields or adjusted with sliders. Each uniform can be reset to its source-authored default, and **Reset all** restores every editable uniform in the selected shader.

For the complete project boundaries, source contract, build-time generator, runtime host, persistence model, lifecycle diagrams, and extension procedure, see [Shader Production Pipeline](shader-pipeline.md).

Run it from the repository root with:

```powershell
dotnet run --project src/B4U.ShaderWorkbench
```

Report runtime-effect compatibility for repository shaders without opening the GUI:

```powershell
dotnet run --project src/B4U.ShaderWorkbench -- --validate
```

Validate only named promotion candidates when unrelated exploratory assets are intentionally incomplete:

```powershell
dotnet run --project src/B4U.ShaderWorkbench -- --validate flagellum-void.glsl groovy-seizure.glsl
```

The source editor saves directly to the selected asset. `Export handoff` writes a sibling `.b4u-preset.json`, reports its absolute path in the footer, and exposes an `Open export folder` action. For example, exporting `shaders/flagellum-void.glsl` creates `shaders/flagellum-void.b4u-preset.json`.

## What The Handoff Contains

The JSON document is a versioned implementation specification, not an installer. It records:

- `schemaVersion`: the handoff contract version. Version 3 includes complete uniform definitions and authored UI groups.
- `shader` and `asset`: the shader name and repository-relative GLSL path.
- `previewHeight`, `previewMode`, and `theme`: the conditions used for the final evaluation.
- `sourceMatchesAsset`: whether the editor source exactly matched the saved GLSL at export time. Save the GLSL and export again when this is `false`.
- `uniforms`: one object per editable component containing its current `value`, authored `default`, `minimum`, `maximum`, and `group`.

Theme-managed uniforms are deliberately absent because production resolves them from the active `AppBrush.Surface.AppPrimary` palette. The handoff file remains visible to Git so it can be reviewed or committed with a shader promotion when useful.

## Promote A Shader Into B4U

Production shaders use the shared `B4U.Shaders` adapter and the `B4U.ShaderGenerator` incremental source generator. A production GLSL asset declared as a `B4UShader` `AdditionalFile` generates embedded SkSL plus strongly typed uniform descriptors during compilation. B4U never reads GLSL or handoff JSON at runtime.

Generated shaders render through `RuntimeShaderBackground`, which owns the common Skia effect lifetime, theme uniforms, inactive-window throttling, animation clock, and generic persisted uniform bindings. Legacy hand-authored controls remain supported while they are migrated.

Promotion remains an intentional product decision:

1. Save the GLSL, test it in Top bar and Full canvas views, and check every supported theme at representative header heights.
2. Export the handoff and verify `sourceMatchesAsset` is `true`.
3. Add the GLSL to the production `AdditionalFiles` in `B4U.csproj`, with stable ID, class name, and display-name metadata. Do not copy SkSL into a control.
4. Map its pattern to the generated definition in `RuntimeShaderBackground`. Generated numeric uniforms use the generic persisted settings map and compiled-binding parameter UI until a deliberately smaller production surface is chosen.
5. Extend `TopBarAnimationPattern`; preserve explicit numeric values because the enum is persisted.
6. Add the option, selection flags, original-value restoration, and save/cancel behavior in `SettingsDialogViewModel.Animation.cs`.
7. Add pattern-specific controls to `AnimationSettingsPageView.axaml`, then instantiate and bind the background in `HeaderStatusView.axaml`.
8. Add settings/adapter tests, update `top-bar-animation.md`, and run the focused tests plus `dotnet run --project src/B4U.ShaderWorkbench -- --validate`.

The standalone GLSL remains the sole editable shader reference after promotion. Generator diagnostics fail the application build when a production uniform lacks an explicit default or range.

## Original-Work Provenance

For shaders adapted from an unattributed or unclear source, treat visual transformation as an engineering requirement, not a substitute for licensing. Rad Vortex deliberately preserves the successful 3D vortex and camera composition while replacing the rounded-box artwork with a three-axis toroidal orbital glyph. Preserve any known attribution in source comments and repository notes, and obtain permission or replace the asset when the original license cannot be established. This workbench cannot provide a legal determination that a shader is safe to distribute.

The theme selector applies B4U's Dark, Light, Aquatic, Desert, Dusk, and Night Sky resource schemes to the complete workbench. Theme-managed shader colors are supplied from `AppBrush.Surface.AppPrimary` and its five production palette colors; animation-specific numeric and tint-weight uniforms remain editable.

The source pane uses AvaloniaEdit with GLSL TextMate highlighting. The preview selector offers the production top-bar composition and an unobstructed full-canvas mode. Live compilation is briefly debounced and only the visible preview animates or recompiles.

Runtime diagnostics are written with Serilog to `%USERPROFILE%\.b4u\shader-workbench\logs\log<date>.txt`. Editor lifecycle entries include loaded source length, binding state, selected TextMate grammar, and AvaloniaEdit document length so startup and synchronization problems can be diagnosed after a reproduction.

## Define Editable Uniforms

The canonical metadata syntax is a trailing comment on the uniform declaration:

```glsl
uniform float u_speed; // default(0.4); range(0.0, 2.0); group(Motion); overall time scale
uniform vec3 u_tint;   // default(vec3(1.5, 0.5, 3.0)); range(0.0, 4.0); group(Tone); RGB weights
```

The rules are:

- Supported editable types are `float`, `vec2`, `vec3`, and `vec4`.
- Metadata must be on the same line after `//`. Descriptive prose may appear anywhere in the comment because `default(...)`, `range(...)`, and `group(...)` are removed before the description is stored.
- `default(...)` is the value loaded when the shader is selected or reloaded. Vector defaults require `vecN(...)` with one value per component.
- `range(minimum, maximum)` defines the slider and numeric-input bounds. For vectors, the same range currently applies to every component.
- `group(name)` places related sliders in a named box in both the Workbench and B4U settings. Source order determines group order; missing or blank groups use `General`. Vector components inherit the uniform's group.
- The default should fall inside the range. An out-of-range default is clamped, and an invalid range where minimum is not less than maximum is discarded.
- The older `~0.4` and `~vec3(...)` default notation remains supported, but new and edited shaders should use `default(...)`.

When no valid range is present, the workbench must invent one: maximum is `max(2, abs(default) * 4)`, while minimum is zero unless the default is negative, in which case it is the negative maximum. The uniform rail labels this as `(inferred)`; authored metadata is labeled `(source)`. Inferred bounds are exploratory only and should not be promoted into B4U without review.

Changing metadata while editing updates the bounds immediately but preserves the current slider value when it remains valid. Use Reload when you want the newly authored default applied as the current value.

The handoff distinguishes the current tuned value from the source default and range:

```json
"u_speed": {
  "value": 0.72,
  "default": 0.4,
  "minimum": 0,
  "maximum": 2,
  "group": "Motion"
}
```

Background and palette uniforms are engine-managed and do not appear in the editable rail or handoff. Ribbon uses the production `u_background_color` plus `u_palette_0` through `u_palette_4` contract, while effects such as Comets, Rad Vortex, and Groovy Seizure consume the semantic low/mid/high palette roles and an editable theme-mix strength.

The adapter accepts B4U's conventional Shadertoy-style `mainImage` GLSL and removes WebGL precision/preprocessor wrappers for SkSL. Production remains the authority: a candidate is ready only when it compiles in the workbench, reads well beneath representative header controls at the intended height, and has acceptable motion and loop cost.
