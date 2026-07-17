# B4U UI Playground

Lightweight Avalonia host for iterating on reusable controls from `B4U.UI` without loading the B4U application shell.

Run from the repository root:

```powershell
.\B4U.UI.Playground\run.ps1
```

The initial page exercises `CustomizeableToolBar` in horizontal and vertical orientations. Hover over
an icon in the vertical rail for about a second to open the full-detail overlay. Move into the overlay
to keep it open. Use the edit button to reorder and hide items. Press `Escape` during an edit session
to restore its original order and visibility.

After the first build, use `.\B4U.UI.Playground\run.ps1 -NoBuild` to launch the existing output.
