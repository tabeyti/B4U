# B4U Shader Workspace

This repository-level directory owns shader authoring inputs shared by B4U, B4U.ShaderWorkbench, B4U.ShaderGenerator, and shader tests.

- `*.glsl` files are the canonical editable shader sources.
- `*.b4u-preset.json` files are optional review handoffs exported by the workbench.
- B4U does not load either file type at runtime.
- Production shaders opt in as `AdditionalFiles` in `src/B4U/B4U.csproj`; the generator embeds adapted SkSL and uniform descriptors into compiled C#.
- Keep a preset beside its matching GLSL file.

See [Shader Production Pipeline](../docs/src/content/docs/features/shader-pipeline.md) for architecture, contracts, promotion, validation, and troubleshooting.
