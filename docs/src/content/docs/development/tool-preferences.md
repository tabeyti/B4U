# Tool Preferences

Tool preferences are opt-in, per-tool UI state stored in `UserSettings.ToolPreferences`.
Use them for view preferences that make a tool feel familiar between sessions without forcing every user into persisted state.

Use explicit tool settings instead when the value changes application behavior, needs a dedicated dialog, or should always persist.
Examples: History max result policy and Search guardrails are settings. Nav filter mode, Pending layout, Streams view mode, and Time-lapse word wrap are preferences.

## User Opt-In

Tools that register preferences show a **Save view preferences** checkbox on the Settings dialog's **Tools** page.
They also show **Save Tool Preferences** in the dock tab context menu as a shortcut.
When the user enables persistence, B4U saves the tool's current preference values immediately and then saves future changes.
When the user disables it, values remain in `usersettings.json` but are not restored or updated until the user enables the option again.

## Implementation

Set a stable `Id`, make sure DI passes `IToolPreferenceService`, then register each preference.
Do not use localized or punctuation-heavy display titles as preference ids; keep `Id` stable and set `Title` separately when needed.
Do this after the tool has created any option collections and subscriptions needed by the setters.

```csharp
public partial class YourToolViewModel : ToolViewModelBase
{
    [Reactive] private YourViewMode _viewMode = YourViewMode.List;
    [Reactive] private bool _showArchived;

    public YourToolViewModel(IToolPreferenceService? toolPreferenceService = null)
    {
        Id = Title = "Your Tool";

        InitializeToolPreferences(toolPreferenceService);
        RegisterToolPreference(nameof(ViewMode), nameof(ViewMode), () => ViewMode, value => ViewMode = value);
        RegisterToolPreference(nameof(ShowArchived), nameof(ShowArchived), () => ShowArchived, value => ShowArchived = value);
    }
}
```

Preference keys are stable persisted contract names. Prefer `nameof(Property)` for simple properties. Use a literal key only when the persisted value is not the property type, such as storing an enum behind a selected option object.

```csharp
RegisterToolPreference(
    "DepotTypeFilter",
    nameof(SelectedDepotTypeFilterOption),
    GetSelectedDepotTypeFilter,
    value => SelectedDepotTypeFilterOption = ResolveDepotTypeFilterOption(value));
```

## What To Persist

Good candidates:

- View mode or layout mode.
- Local filter toggles and filter text.
- Display toggles such as word wrap, metadata visibility, and graph node width.
- Tool-local limits that are clearly presentation defaults.

Avoid persisting:

- Current selections, active files, changelist IDs, and other session navigation state.
- Server-derived data or caches.
- Values that belong in a real settings dialog because they alter behavior globally or need validation.

## Tool Settings Page

The Settings dialog's **Tools** page is populated from `IToolCatalogService`.
Each tool that has registered preferences appears with a **Save view preferences** checkbox.
Each tool that overrides `HasToolSettings` also appears with a **Settings** button that opens the tool's dedicated settings dialog.

When adding a new tool with preferences, register the tool with an explicit factory if constructor injection uses optional parameters. The factory must pass `IToolPreferenceService`; otherwise the opt-in UI can render but persistence will not save.

## Storage Shape

`usersettings.json` stores preferences by tool id:

```json
{
  "ToolPreferences": {
    "Streams": {
      "IsEnabled": true,
      "Values": {
        "ViewMode": "Graph",
        "ShowDeleted": false
      }
    }
  }
}
```

The preference service stores typed JSON values through `System.Text.Json`.
If a stored value cannot be converted to the requested type, it is ignored and the tool keeps its default.
