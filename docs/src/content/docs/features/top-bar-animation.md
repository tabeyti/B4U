# Top-Bar Animation

B4U renders the header background with selectable Skia runtime shader controls backed by persisted `TopBarAnimationSettings` in `usersettings.json`.

Generated shader architecture and promotion contracts are documented in [Shader Production Pipeline](shader-pipeline.md). This page focuses on the user-visible top-bar feature and its current patterns.

## Settings

The Settings dialog Animation page exposes a pattern selector plus pattern-specific controls:

- Ribbon, Ethereal, Flipping Glass, Flagellum Void, Groovy Seizure, and Vanity controls are generated from each canonical GLSL file's defaults, ranges, descriptions, and integral hints.
- Previously persisted Flow Canvas selections are migrated to Ribbon because the legacy embedded shader has been removed.

All authored generated parameters are intentionally visible for this production pass and can be pruned without changing the runtime host or persistence contract.

Changes are applied immediately for preview through `UserSettings.TopBarAnimation` and are persisted only when the dialog is saved. Cancelling the dialog restores the original animation values.

Generated shader parameters can be edited directly as validated numeric text or adjusted with their sliders. Each parameter has a reset action that restores its GLSL-authored default, and **Reset all** restores every parameter for the selected shader.

## Implementation

`RuntimeShaderBackground` renders every promoted shader, and `GeneratedShaderCatalog` maps persisted patterns to their generated definitions. The generator adapts and embeds all six canonical `shaders/*.glsl` inputs at build time; the runtime supplies generated numeric bindings and engine-managed theme uniforms. The old embedded Flow Canvas control is no longer instantiated; its persisted enum value routes to Ribbon for compatibility. The old Ribbon, Ethereal, and Flipping Glass controls remain in source only as rollback references and are not instantiated.

All shader controls resolve top-bar colors from the active `AppBrush.Surface.AppPrimary*` theme resources. Ribbon uses the full palette for layered bands. Generated effects reproduce the semantic background exactly outside their visible geometry, avoiding seams even when Avalonia uses an intermediate custom-draw surface. The host also supplies relative theme luminance, allowing Groovy Seizure, Flipping Glass, Flagellum Void, and Ethereal to move toward `Palette0` on light surfaces instead of saturating into white. Ethereal's RGB tint sliders remain weights applied on top of the selected themed accent.

The shared host pauses its frame timer and elapsed shader clock while the containing window is inactive. This avoids queuing animation invalidations while the OS throttles background rendering and resumes from the same shader time when focus returns.
