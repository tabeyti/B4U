# B4U UI Playground

`B4U.UI.Playground` is the lightweight gallery for iterating on reusable controls, animations, and
small visual effects without loading the B4U application shell.

Run from the repository root:

```powershell
.\scripts\run-playground.ps1
```

After the first build, use `-NoBuild` to launch the existing isolated output:

```powershell
.\scripts\run-playground.ps1 -NoBuild
```

## What belongs here

Add an in-process gallery page when the experiment:

- depends on `B4U.UI` and ordinary Avalonia packages already used by the host;
- starts cheaply and has no application-service setup;
- can isolate its sample state in a small ViewModel;
- demonstrates a reusable control, animation, style, or focused effect.

Keep a separate companion application when the experiment needs an editor, file discovery, linked
application sources, specialized packages, logging, or a lifecycle unlike an ordinary gallery page.
The Companion labs page indexes these applications without referencing their assemblies. Today that
includes `B4U.ShaderWorkbench` and `B4U.SplashPreview`.

This consolidates discovery and conventions without consolidating startup cost.

## Adding a page

Page discovery is explicit and reflection-free:

1. add a `PlaygroundPageViewModel` subclass;
2. add a passive `UserControl` with only `InitializeComponent()` in code-behind;
3. register the ViewModel in `MainWindowViewModel.Pages`;
4. map the ViewModel to its view with a typed `DataTemplate` in `App.axaml`;
5. keep reusable implementation in `B4U.UI` and sample-only implementation in this project.

Explicit registration makes dependencies and startup work visible in review. It also avoids assembly
scanning and reflection as the gallery grows.

## Current pages

- Overview: placement rules and the page recipe.
- CustomizeableToolBar: horizontal and vertical samples, Edge-style expansion, customization, and
  persistence payloads.
- Hover borders: the shared conic-brush implementation beside the retained SkSL experiment.
- Companion labs: commands and rationale for specialized preview applications.
