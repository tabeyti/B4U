# Top-Bar Animation

B4U renders the header background with selectable Skia runtime shader controls backed by persisted `TopBarAnimationSettings` in `usersettings.json`.

## Settings

The Settings dialog Animation page exposes a pattern selector plus pattern-specific controls:

- Ribbon shape and motion: ribbon count, animation speed, wave height, wave frequency, wave detail, ribbon width, layer spacing, shadow strength, edge glow, edge fade width, edge fade strength, parallax depth, and parallax speed.
- Ribbon-local effects: parallax depth, parallax speed, sheen strength, sheen width, sheen speed, and sheen frequency. Effects that alter the bound background color are intentionally not exposed so the banner blends with neighboring controls.
- Ethereal motion and structure: animation speed, flow speed, brightness, band height, band softness, march iterations, step base, step growth, detail strength, vertical squash, falloff, and RGB tint weights.
- Flipping Glass shape, motion, and color: orb count, zoom, rotation, orb scale and depth, path frequencies and multiplier, field frequency, animation speed, shear, warp controls, palette phase/cycle/spread, RGB phase axes, brightness, and gamma.

Changes are applied immediately for preview through `UserSettings.TopBarAnimation` and are persisted only when the dialog is saved. Cancelling the dialog restores the original animation values.

## Implementation

`B4U/Controls/RibbonBackground.cs`, `B4U/Controls/EtherealBackground.cs`, `B4U/Controls/FlippingGlassBackground.cs`, and `B4U/Controls/FlowCanvasBackground.cs` own the runtime shaders. Their standalone shader references are `B4U/Assets/bg-ribbon.glsl`, `B4U/Assets/ethereal.glsl`, `B4U/Assets/flipping-glass.glsl`, and `B4U/Assets/flow_canvas.glsl`. Keep uniform names aligned when adding shader parameters so settings can remain tweakable through the dialog. Flow Canvas exposes speed, ray/detail cost, turbulence, brightness, and center-band framing while deriving its colors from the active application theme.

All shader controls resolve top-bar colors from the active `AppBrush.Surface.AppPrimary*` theme resources. Ribbon uses the full palette for layered bands. Ethereal uses `AppBrush.Surface.AppPrimary` for the base color and `AppBrush.Surface.AppPrimary.Palette4` as its themed glow color; the RGB tint sliders are weights applied on top of that themed accent. In light and desert themes, Ethereal and Flipping Glass render their animation as darker smoke mixed toward `AppBrush.Surface.AppPrimary.Palette0` instead of adding brightness, which keeps the effects visible on light headers.

Each shader control pauses its frame timer and elapsed shader clock while its containing window is inactive. This avoids queuing animation invalidations while the OS throttles background rendering and resumes from the same shader time when focus returns.
