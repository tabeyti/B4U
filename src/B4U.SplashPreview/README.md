# B4U Splash Preview

Lightweight Avalonia host for iterating on the startup splash animation without building the full B4U app.

The project references `B4U.UI` and links these app files directly:

- `src/B4U/Controls/SplashScreenControl.axaml`
- `src/B4U/Controls/SplashScreenControl.axaml.cs`
- `src/B4U/Animations/SplashScreen.axaml`
- `src/B4U/Assets/icon.svg`

Run from the repository root:

```powershell
.\scripts\run-splash-preview.ps1
```

The splash starts immediately. Click the window, press `Space`, press `Enter`, or press `R` to replay it.

After the first build, use `.\scripts\run-splash-preview.ps1 -NoBuild` when only replaying the already-built preview.

Timing values live in `src/B4U/Animations/SplashAnimationSettings.cs`. Adjust the named duration, cue, stagger, spin, and scale values there instead of editing repeated XAML keyframes.
