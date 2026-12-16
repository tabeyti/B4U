# B4U Agent Guide: Docking and Layouts

Load this file when work touches Dock.Avalonia, dockable tools, tool activation, saved layouts, layout settings, or the sidebar layout system.

## Docking

- B4U uses Dock.Avalonia.
- Most tools are single-instance and persistent for the session.
- `src/B4U/ViewModels/DockFactory.cs` creates and initializes the dock layout.
- Use `CommandRelayManager.ActivateDockable(...)` to bring tools into view.

## Adding a new dockable tool

1. Create `YourToolViewModel : ToolViewModelBase` in `src/B4U/ViewModels/Tools/`.
2. Create `YourToolView : ReactiveUserControl<YourToolViewModel>` in `src/B4U/Views/Tools/`.
3. Register the ViewModel as a lazy singleton in `App.axaml.cs`.
4. Map ViewModel to View in `ViewLocator.cs`.
5. Inject the ViewModel into `DockFactory`.
6. Place it into a `ToolDock` within `CreateLayout()`.
7. Add cross-tool flows in `CommandRelayManager` if needed.
8. Use `AppState` for shared selections when the state is truly shared navigation/session context.

## Layouts

- Layouts are user-defined arrangements of tools that can be saved and switched between.
- Each layout has its own dock layout JSON file for independent tool arrangements.
- Layout icons appear in the left sidebar.
- Clicking a layout icon switches layouts.
- The layout icon context menu provides edit, save, and delete actions.
- Never persist `WindowState.Minimized`.

## Layout types and services

- `LayoutDefinition` at `src/B4U/Models/LayoutDefinition.cs`: model for layout metadata such as name, description, icon, color, default flag, and dock layout file name.
- `LayoutSettings` at `src/B4U/Configuration/LayoutSettings.cs`: manages the collection of layouts and their associated dock layout files, stored as `layout-{id}.json`.
- `ILayoutService` at `src/B4U/Services/Base/ILayoutService.cs`: interface for layout CRUD and switching.
- `LayoutService` at `src/B4U/Services/LayoutService.cs`: implementation for create, update, delete, and switch.
- `LayoutSidebarViewModel` at `src/B4U/ViewModels/LayoutSidebarViewModel.cs`: manages sidebar layout icons.
