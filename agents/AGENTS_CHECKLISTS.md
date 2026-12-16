# B4U Agent Guide: Practical Checklists and Current Tool Notes

Load this file when adding services, tools, AppState properties, or working on the current Users tool.

## Add a new service

1. Create interface at `src/B4U/Services/Base/IYourService.cs`.
2. Create implementation at `src/B4U/Services/YourService.cs`.
3. Register in `App.axaml.cs` with `RegisterLazySingleton<IYourService, YourService>()`.
4. Constructor-inject into ViewModels or managers.

## Add a new dockable tool

1. Create `src/B4U/ViewModels/Tools/YourToolViewModel.cs : ToolViewModelBase`.
2. Create `src/B4U/Views/Tools/YourToolView.axaml(.cs) : ReactiveUserControl<YourToolViewModel>`.
3. Register the ViewModel as a lazy singleton in `App.axaml.cs`.
4. Map ViewModel to View in `ViewLocator.cs`.
5. Inject into `DockFactory.cs` and add to a `ToolDock`.
6. Add cross-tool flows in `CommandRelayManager` if needed.
7. Use `AppState` for shared selections.

## Add AppState properties

1. Add a `[Reactive]` property in `src/B4U/State/AppState.cs` only when the value is truly shared navigation/session context.
2. Consumers subscribe through `WhenAnyValue`.
3. If the value is tool-specific data, keep it in the owning ViewModel or service instead.
4. If multiple tools depend on an action, prefer a `CommandRelayManager` method or explicit request model.

## Users tool: current notes

- `UsersViewModel` and `UsersView` are registered as a singleton dockable tool.
- The data source is `PerforceService.UsersAsync()`.
- Users are displayed in a paginated and filterable `TreeDataGrid`.
- The context menu action `Show In: History` must route through `CommandRelayManager.ShowUserInHistoryAsync(...)`.
- User history uses submitted changes fetched by user and hands them to `HistoryToolViewModel`, which owns its result set.
