# Adding a New Tool

This guide walks through creating a new dockable tool panel in B4U.

## Overview

Tools are the primary UI components in B4U. Each tool is a dockable panel that can be arranged, pinned, or hidden by the user. Floating breakout windows are disabled at the dock factory/catalog level.

## Step-by-Step

### 1. Create the ViewModel

Create `YourToolViewModel.cs` in `src/B4U/ViewModels/Tools/`:

```csharp
using B4U.ViewModels.Base;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

public partial class YourToolViewModel : ToolViewModelBase
{
    [Reactive] private string _someProperty = string.Empty;
    
    public YourToolViewModel()
    {
        Id = "YourTool";
        Title = "Your Tool";
    }
    
    [ReactiveCommand]
    private async Task LoadDataAsync()
    {
        // Implementation
    }
}
```

### 2. Create the View

Create `YourToolView.axaml` in `src/B4U/Views/Tools/`:

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:B4U.ViewModels.Tools"
             x:Class="B4U.Views.Tools.YourToolView"
             x:DataType="vm:YourToolViewModel">
    
    <Grid>
        <!-- Your UI here -->
    </Grid>
</UserControl>
```

Create `YourToolView.axaml.cs`:

```csharp
using Avalonia.ReactiveUI;
using B4U.ViewModels.Tools;

namespace B4U.Views.Tools;

public partial class YourToolView : ReactiveUserControl<YourToolViewModel>
{
    public YourToolView()
    {
        InitializeComponent();
    }
}
```

### 3. Register the ViewModel

In `ToolRegistrations.cs`, register the ViewModel as a lazy singleton:

```csharp
SplatRegistrations.RegisterLazySingleton<YourToolViewModel>();
```

### 4. Map View to ViewModel

In `ViewLocator.cs`, add to the dictionary:

```csharp
{ typeof(YourToolViewModel), () => new YourToolView() },
```

### 5. Add to the Tool Catalog

In `ToolRegistrations.cs`, add the tool to the central shell catalog with a stable ID and a factory:

```csharp
CreateToolDefinition(
    "YourTool",
    () => Locator.Current.GetService<YourToolViewModel>()!,
    showInSidebar: true,
    includeInDefaultLayout: true,
    ToolCatalogService.PrimaryToolDockId)
```

Choose the shell metadata intentionally:

- `showInSidebar`: adds the tool to the right-hand launcher
- `includeInDefaultLayout`: places the tool into the default saved layout
- `defaultDockId`: chooses the default dock region

The catalog stores lazy definitions. Do not resolve the tool ViewModel just to build the catalog; use the factory so startup does not instantiate every registered tool.

### 6. DockFactory integration

No additional hardcoded list entry is normally needed in `DockFactory.cs`.

`DockFactory` reads `IToolCatalogService` and builds the default tool docks from the catalog, so adding the tool definition above is the shell-registration step.

The Ctrl+P tool palette also reads the same catalog through `ToolPaletteService`, so a cataloged tool appears in the keyboard launcher without separate palette wiring.

### 7. Add Cross-Tool Flows (Optional)

If your tool needs to communicate with others:

1. Add properties to `AppState.cs` only if the value is shared navigation/session context
2. Keep tool-specific data inside the owning ViewModel or service
3. Add or extend the focused workflow service that owns the user-visible action
4. Subscribe to `AppState` changes in your ViewModel only when the tool reacts to shared context

### 8. Add Opt-In Preferences (Optional)

If the tool has UI preferences worth restoring, register them through `ToolViewModelBase`.
Users opt in from Settings > Tools, or from the dock tab context menu with **Save Tool Preferences**.

```csharp
public YourToolViewModel(IToolPreferenceService? toolPreferenceService = null)
{
    Id = Title = "Your Tool";

    InitializeToolPreferences(toolPreferenceService);
    RegisterToolPreference(nameof(ViewMode), nameof(ViewMode), () => ViewMode, value => ViewMode = value);
}
```

See [Tool Preferences](tool-preferences.md) for when to use preferences instead of tool settings.

## Checklist

- [ ] ViewModel extends `ToolViewModelBase`
- [ ] View extends `ReactiveUserControl<TViewModel>`
- [ ] ViewModel registered as lazy singleton
- [ ] View mapped in `ViewLocator.cs`
- [ ] Added to the lazy catalog in `ToolRegistrations.cs`
- [ ] Uses `[Reactive]` for properties
- [ ] Uses `[ReactiveCommand]` for commands
- [ ] No code-behind logic beyond `InitializeComponent()`
- [ ] Registers opt-in preferences for user-facing view state that should survive sessions
- [ ] Confirmed the tool appears in the sidebar and Ctrl+P palette when `showInSidebar` is enabled

## Example: Minimal Tool

See `UsersViewModel` and `UsersView` for a complete example of a simple data-display tool.
