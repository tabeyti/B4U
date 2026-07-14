# Shader Asset Scoped Guide

For `.glsl` changes in this directory, load `../../agents/AGENTS_SHADER_WORKBENCH.md`.

- Preserve Shadertoy-compatible source that `ShaderSourceAdapter` can translate to SkSL.
- Declare tweakable numeric inputs with canonical same-line metadata: `uniform float u_name; // default(value); range(min, max); description`. Do not ship production candidates with inferred ranges.
- Use engine-managed B4U theme uniforms instead of hardcoded theme colors.
- Keep promoted assets synchronized with the embedded SkSL in their production control under `B4U/Controls/`.
- Run shader adapter compilation tests after changing GLSL.

These instructions apply to shader assets; follow the root guide for other asset types.
