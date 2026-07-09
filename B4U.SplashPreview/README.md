# B4U Splash Preview

Lightweight Avalonia host for iterating on the startup splash animation without building the full B4U app.

The project references `B4U.UI` and links these app files directly:

- `B4U/Controls/SplashScreenControl.axaml`
- `B4U/Controls/SplashScreenControl.axaml.cs`
- `B4U/Animations/SplashScreen.axaml`
- `B4U/Assets/icon.svg`

Run from the repository root:

```powershell
.\B4U.SplashPreview\run.ps1
```

The splash starts immediately. Click the window, press `Space`, press `Enter`, or press `R` to replay it.

After the first build, use `.\B4U.SplashPreview\run.ps1 -NoBuild` when only replaying the already-built preview.

Timing values live in `B4U/Animations/SplashAnimationSettings.cs`. Adjust the named duration, cue, stagger, spin, and scale values there instead of editing repeated XAML keyframes.
