---
title: Shader Workbench
description: Iterate on top-bar shaders against production-faithful B4U chrome.
---

`B4U.ShaderWorkbench` is a companion Avalonia application for vetting and tuning fragment shaders before integrating them into B4U proper. It reads every `.glsl` file in `B4U/Assets`, compiles edits live through Skia runtime effects, discovers scalar uniforms, and renders at the same short, wide dimensions and over the same semantic theme surfaces as the real header.

Run it from the repository root with:

```powershell
dotnet run --project B4U.ShaderWorkbench
```

Report runtime-effect compatibility for repository shaders without opening the GUI:

```powershell
dotnet run --project B4U.ShaderWorkbench -- --validate
```

The source editor saves directly to the selected asset. `Export preset` writes a sibling `.b4u-preset.json` containing the preview height and current scalar uniform values. Treat this file as the handoff specification when creating the production control and `TopBarAnimationSettings` defaults.

The theme selector applies B4U's Dark, Light, Aquatic, Desert, Dusk, and Night Sky resource schemes to the complete workbench. Theme-managed shader colors are supplied from `AppBrush.Surface.AppPrimary` and its five production palette colors; animation-specific numeric and tint-weight uniforms remain editable.

The source pane uses AvaloniaEdit with GLSL TextMate highlighting. The preview selector offers the production top-bar composition and an unobstructed full-canvas mode. Live compilation is briefly debounced and only the visible preview animates or recompiles.

Runtime diagnostics are written with Serilog to `%USERPROFILE%\.b4u\shader-workbench\logs\log<date>.txt`. Editor lifecycle entries include loaded source length, binding state, selected TextMate grammar, and AvaloniaEdit document length so startup and synchronization problems can be diagnosed after a reproduction.

Shader assets expose live controls as `uniform float` declarations. A comment may specify both its initial value and slider bounds, for example `// ~0.0; range(-1.0, 1.0)`. Background and palette uniforms are engine-managed: Ribbon uses the production `u_background_color` plus `u_palette_0` through `u_palette_4` contract, while effects such as Comets, Rad Vortex, and Groovy Seizure consume the semantic low/mid/high palette roles and an editable theme-mix strength.

The adapter accepts B4U's conventional Shadertoy-style `mainImage` GLSL and removes WebGL precision/preprocessor wrappers for SkSL. Production remains the authority: a candidate is ready only when it compiles in the workbench, reads well beneath representative header controls at the intended height, and has acceptable motion and loop cost.
