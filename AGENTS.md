# B4U Agent Guide

This is the always-loaded agent guide for the B4U project. Keep this file small. Load the companion `AGENTS_*.md` files only when the task touches that area.

## Load-on-demand companion files

- `agents/AGENTS_UI.md`: Avalonia views, XAML, styling, resources, bindings, TreeDataGrid, custom controls.
- `agents/AGENTS_REACTIVE_DI.md`: ReactiveUI, source generators, AppState, Splat DI, ViewLocator.
- `agents/AGENTS_DOCKING_LAYOUTS.md`: Dock.Avalonia tools, dock layout creation, saved layouts.
- `agents/AGENTS_COMMANDS_MENUS.md`: CommandRelayManager, cross-tool commands, context menus.
- `agents/AGENTS_PERFORCE.md`: Perforce service rules, file-state operations, adding P4 API calls.
- `agents/AGENTS_TESTING_BUILD.md`: xUnit, Avalonia Headless, functional test rules, local build commands, known environment workarounds.
- `agents/AGENTS_DIALOGS.md`: Ursa dialog system, dialog ViewModels, custom modal API rules.
- `agents/AGENTS_CONFIGURATION_LOGGING.md`: appsettings/usersettings/layoutsettings, notifications, Serilog.
- `agents/AGENTS_SHADER_WORKBENCH.md`: shader workbench architecture, GLSL contracts, preset handoff, production promotion.
- `agents/AGENTS_CHECKLISTS.md`: practical implementation checklists and current Users tool notes.

## Build, run, and test entry point

- Use `scripts\b4u.ps1` for build, run, restore, and test tasks. It always uses isolated `.scratch` artifacts because Visual Studio is expected to be open on this solution.
- Load `agents/AGENTS_TESTING_BUILD.md` before changing or running validation commands.
- Start with the affected entry points and a focused test filter. A test run also compiles its project references. After a solution build, use `-Task Test -NoBuild` to reuse the output.
- For Windows desktop verification and releases, use the commands in [Testing](engineering/development/testing.md) and [Releasing B4U](engineering/development/releasing.md).

## Core principles: non-negotiable

### SOLID

- Single Responsibility: every class has exactly one reason to change.
- Open/Closed: extend behavior via composition and interfaces. Avoid modifying stable code paths when adding features.
- Liskov Substitution: derived types must be safely substitutable without changing expected behavior or contract.
- Interface Segregation: prefer small focused interfaces. Avoid god interfaces.
- Dependency Inversion: depend on abstractions. Wire concrete types in the composition root only.

### MVVM

- Views are passive. No UI logic in code-behind beyond `InitializeComponent()` and `WhenActivated` setup.
- Route all inputs to ViewModels via bindings, commands, and behaviors.
- ViewModels are UI-framework agnostic and unit-testable.
- Models and services contain business logic and data access. ViewModels orchestrate them through DI.
- Prefer composition in ViewModels, services, and code over inheritance except where framework base types are required, such as `ReactiveObject` for ViewModels or `ToolViewModelBase` for dockable tools.

### Documentation

- Document feature updates, refactors, and system changes.
- Tool-specific updates should go in the associated tool document when one exists.
- System feature updates should go in the associated feature doc.

## Architecture

### Layers

- UI: Avalonia views and XAML. Visual composition only.
- Presentation: ViewModels, state, commands, reactive composition.
- Domain/Services: business logic, parsing, validation, domain rules.
- Infrastructure: file system, persistence, external integrations such as Perforce.

### Boundaries

- UI depends on Presentation.
- Presentation depends on Domain.
- Infrastructure is depended on by Domain or Presentation through interfaces.
- Domain must not reference UI or Avalonia types.

### Project structure

- `src/B4U/`: main application: Views, ViewModels, Services, Configuration, State.
- `src/B4U.Perforce/`: Perforce integration library: records, service, extensions.
- `src/B4U.Core/`: shared core types and utilities.

### Naming and file layout

- Tool ViewModels: `src/B4U/ViewModels/Tools/`, with feature subfolders such as `Pending/`.
- Tool Views: `src/B4U/Views/Tools/`, mirroring ViewModel structure.
- Non-tool ViewModels: `src/B4U/ViewModels/`, such as `HeaderStatusViewModel` and `MainWindowViewModel`.
- Services: implementations in `src/B4U/Services/`; interfaces in `src/B4U/Services/Base/`.
- Naming: `FooViewModel` maps to `FooView`.
- Views derive from `ReactiveUserControl<TViewModel>`.

## General code conventions

- No code-behind event handlers except `InitializeComponent()` and `WhenActivated` setup.
- Avoid static state except truly immutable constants.
- Prefer explicit types where clarity improves. Avoid `var` in public APIs.
- All public APIs must be documented.
- Avoid magic numbers. Give non-obvious numeric values named constants, resource tokens, or documented configuration.
- Do not remove fields or sections from Perforce specs as a workaround. Preserve server-emitted spec structure unless the user explicitly requests field removal or the Perforce command contract requires it.
- Commit messages must use `area: concise imperative description`, such as `pending: add changelist actions`.
- When adding new implementations, preserve the old thing if possible to make rollback easier.
- If unsure of something, ask for input.

## Performance rules

- Prefer allocation-free APIs: `Span<T>`, `ReadOnlySpan<T>`, `Memory<T>`, `ValueTask`, `ArrayPool<T>`, and `System.Buffers`.
- Avoid LINQ in hot paths. Use loops and pre-sized collections.
- Minimize boxing and virtual dispatch in tight loops.
- Avoid unnecessary allocations in render and update loops.
- Profile before and after optimizations and document expected gains.

## Reflection and source generation

- Avoid reflection whenever possible.
- Prefer source generators, especially incremental generators, before any reflection-based approach.
- If reflection is the only viable option, ask the user explicitly before introducing it.
