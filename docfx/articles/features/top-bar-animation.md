# Top-Bar Animation

B4U renders the header ribbon with `RibbonBackground`, a Skia runtime shader backed by persisted `TopBarAnimationSettings` in `usersettings.json`.

## Settings

The Settings dialog Animation page exposes the base ribbon controls and ribbon-local effect controls in two columns:

- Ribbon shape and motion: ribbon count, animation speed, wave height, wave frequency, wave detail, ribbon width, layer spacing, shadow strength, edge glow, edge fade width, edge fade strength, parallax depth, and parallax speed.
- Ribbon-local effects: parallax depth, parallax speed, sheen strength, sheen width, sheen speed, and sheen frequency. Effects that alter the bound background color are intentionally not exposed so the banner blends with neighboring controls.

Changes are applied immediately for preview through `UserSettings.TopBarAnimation` and are persisted only when the dialog is saved. Cancelling the dialog restores the original animation values.

## Implementation

`B4U/Controls/RibbonBackground.cs` owns the runtime shader used by the app. `B4U/Assets/bg-ribbon.glsl` is the standalone shader source reference. Keep uniform names aligned when adding shader parameters so settings can remain tweakable through the dialog.
