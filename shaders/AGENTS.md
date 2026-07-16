# Shader Asset Scoped Guide

For `.glsl` changes in this directory, load `../agents/AGENTS_SHADER_WORKBENCH.md`.

- Preserve Shadertoy-compatible source that `ShaderSourceAdapter` can translate to SkSL.
- Declare tweakable numeric inputs with canonical same-line metadata: `uniform float u_name; // default(value); range(min, max); description`. Do not ship production candidates with inferred ranges.
- Use engine-managed B4U theme uniforms instead of hardcoded theme colors.
- Prefer the generated production path: declare promoted GLSL as a `B4UShader` `AdditionalFile` and map its generated definition in `RuntimeShaderBackground`. Keep legacy embedded controls synchronized until migrated.
- Run shader adapter compilation tests after changing GLSL.

These instructions apply to shader assets; follow the root guide for other asset types.
