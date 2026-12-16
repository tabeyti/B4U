# B4U Agent Guide: ReactiveUI, AppState, and DI

Load this file when work touches ViewModels, commands, reactive state, bindings from VM code, AppState, Splat registrations, or view location.

## ReactiveUI baseline

Reference: https://github.com/reactiveui/ReactiveUI

## ViewModel base

- All ViewModels inherit from `ReactiveObject` through `ViewModelBase` or `ToolViewModelBase`.
- Use `WhenAnyValue`, `ObservableAsPropertyHelper`, and `Interaction<TIn,TOut>` to model state, derived values, and simple confirmation flows.
- Dialogs should use the dialog service rules from `AGENTS_DIALOGS.md`, not raw interactions.

## Source generators: mandatory

- Always use `ReactiveUI.SourceGenerators` for properties and commands.
- Reference: https://github.com/reactiveui/ReactiveUI.SourceGenerators

### Properties

- Use `[Reactive]` on private backing fields.
- Do not manually call `RaiseAndSetIfChanged` unless there is a specific reason.

Example:

```csharp
[Reactive]
private string _name = string.Empty;
```

### Commands

- Use `[ReactiveCommand]` on methods instead of manually creating `ReactiveCommand.Create(...)` or `ReactiveCommand.CreateFromTask(...)`.
- Method names become command names with a `Command` suffix. Example: `Save()` becomes `SaveCommand`.
- Async methods returning `Task` or `Task<T>` become async commands.
- Parameters are supported. Example: `[ReactiveCommand] private void DoSomething(MyType param)`.
- Generated command parameter types must match bound `CommandParameter` values. Shared controls such as user-link/avatar controls may always pass a string parameter, so receiving commands should accept that parameter or the view should omit/adjust `CommandParameter`.
- Exception: use raw `ReactiveCommand.Create(...)` only when advanced features are needed, such as `canExecute` observables or custom schedulers.

## Avalonia ReactiveUI integration

- Use `ReactiveUI.Avalonia` and do not use `Avalonia.ReactiveUI` directly.
- If a third-party dependency requires `Avalonia.ReactiveUI`, such as Dock integration, isolate that dependency to the docking layer and do not reference it from app UI code.

## AppState

- `src/B4U/State/AppState.cs` is a DI singleton for shared navigation/session context.
- Keep tool data in the owning ViewModel or service.
- Do not use `AppState` as an authoritative cache for tool results.
- When a UI selection affects other tools, write the shared navigation/session context to `AppState` in the originating ViewModel instead of coupling ViewModels directly.
- Consumers subscribe through `WhenAnyValue`.
- Add `[Reactive]` properties to `AppState` only when the value is truly shared navigation/session context.
- If multiple tools depend on an action, prefer a `CommandRelayManager` method or explicit request model.

## ViewModel/service boundaries

- Keep ViewModel constructor dependencies at the highest-level abstraction already used by that feature. If a workflow service exists for the feature, prefer extending that workflow interface over injecting lower-level storage, connection, or infrastructure services into the ViewModel.
- ViewModels may expose UI state derived from services, such as icon keys, tooltips, and enabled states, but the service or workflow should own domain/storage checks and mutations.
- Avoid injecting `ConnectionManager`, raw settings, persistence services, or infrastructure services into a ViewModel only to answer whether a command is available or whether an item exists. Add a focused method to the appropriate service interface instead.
- Do not subscribe short-lived document ViewModels to events from singleton services unless the ViewModel has a clear disposal/unsubscription path. For document-hosted tools, prefer singleton host ViewModels such as `ChangeDetailsToolViewModel` to observe singleton service events and refresh their open documents.
- If a UI command both mutates data and shows user feedback, keep that behavior behind a workflow service so every caller gets consistent validation, duplicate handling, notifications, and logging.

## Dependency Injection: Splat

- Use Splat's service locator for DI.
- Do not use `Microsoft.Extensions.DependencyInjection`.
- The composition root is `App.axaml.cs` in `RegisterServices(...)`.
- Default lifetime is lazy singleton through `SplatRegistrations.RegisterLazySingleton<T>()`, unless explicitly stated otherwise.
- Services use `RegisterLazySingleton<IInterface, Impl>()`.
- ViewModels use `RegisterLazySingleton<SomeViewModel>()`.
- Settings use `RegisterConstant(...)` after configuration binding.
- Call `SplatRegistrations.SetupIOC()` after all registrations.

## View location

- Map ViewModel to View in the static dictionary in `src/B4U/ViewLocator.cs`.
- Use the custom non-reflection `ViewLocator` for view lookup.
