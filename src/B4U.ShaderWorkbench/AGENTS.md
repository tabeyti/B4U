# Shader Workbench Scoped Guide

Before changing this project, load:

- `../../agents/AGENTS_SHADER_WORKBENCH.md`
- `../../agents/AGENTS_UI.md` for Avalonia/XAML/editor work
- `../../agents/AGENTS_CONFIGURATION_LOGGING.md` for diagnostics
- `../../agents/AGENTS_TESTING_BUILD.md` before validation

Keep this application independent of `src/B4U/B4U.csproj`; share B4U's visual language through `B4U.UI` and explicit semantic shader uniforms. Export is a reviewable production-handoff specification, not automatic integration into B4U proper.
