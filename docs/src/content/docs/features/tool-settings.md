# Tool Settings Feature

**Status**: Implemented

## Overview

B4Uprovides a generic framework for per-tool settings. Tools can define their own settings classes and dialogs while leveraging a common infrastructure for persistence and UI patterns.

Tool settings are always-on feature configuration. For opt-in view state such as filters, layout modes, and display toggles, use [Tool Preferences](../development/tool-preferences.md) instead. Both are surfaced from Settings > Tools: preferences appear as save toggles, and dedicated tool settings appear as per-tool settings buttons.

---

## Architecture

### Components

| Component | Purpose |
|-----------|---------|
| `IToolSettings` | Marker interface for settings classes |
| `ToolSettingsDialogViewModelBase<T>` | Base class for settings dialog VMs |
| `UserSettings` | Persistence container |
| `ToolViewModelBase.HasToolSettings` | Indicates tool has settings |
| `ToolViewModelBase.OpenToolSettings()` | Opens settings dialog |

---

## Implementation Pattern

### 1. Create Settings Class

```csharp
// B4U/Configuration/HistoryToolSettings.cs
public class HistoryToolSettings : IToolSettings
{
    public const int DefaultMaxResults = 100;
    public const int MinMaxResults = 10;
    public const int MaxMaxResults = 10000;
    
    public bool BindToSubmittedInstance { get; set; } = false;
    public int MaxResults { get; set; } = DefaultMaxResults;
}
```

### 2. Add to UserSettings

```csharp
// B4U/Configuration/UserSettings.cs
public class UserSettings
{
    public HistoryToolSettings? HistoryTool { get; set; }
    // ... other tool settings
}
```

### 3. Create Settings Dialog ViewModel

```csharp
// B4U/ViewModels/Dialogs/HistoryToolSettingsDialogViewModel.cs
public partial class HistoryToolSettingsDialogViewModel : DialogViewModelBase
{
    [Reactive] private bool _bindToSubmittedInstance;
    [Reactive] private int _maxResults;
    
    public HistoryToolSettingsDialogViewModel(HistoryToolSettings settings)
    {
        BindToSubmittedInstance = settings.BindToSubmittedInstance;
        MaxResults = settings.MaxResults;
    }
    
    public HistoryToolSettings ToSettings() => new()
    {
        BindToSubmittedInstance = BindToSubmittedInstance,
        MaxResults = MaxResults
    };
}
```

### 4. Override in Tool ViewModel

```csharp
public partial class HistoryToolViewModel : ToolViewModelBase
{
    public override bool HasToolSettings => true;
    
    public override async Task OpenToolSettings()
    {
        var current = _userSettings.HistoryTool ?? new HistoryToolSettings();
        var result = await _dialogService.ShowHistoryToolSettingsDialogAsync(current);
        if (result != null)
        {
            ApplySettings(result);
            PersistSettings();
        }
    }
}
```

---

## UI Integration

Tools with settings show a gear icon in their toolbar/header. Clicking opens the settings dialog.

```xml
<Button Command="{Binding OpenToolSettingsCommand}"
        IsVisible="{Binding HasToolSettings}">
    <i:Icon Value="mdi-cog" />
</Button>
```

---

## Reference Implementation

The History tool serves as the reference implementation:
- `HistoryToolSettings` - Settings class
- `HistoryToolSettingsDialogViewModel` - Dialog VM
- `HistoryToolSettingsDialogView` - Dialog View
- `HistoryToolViewModel.OpenToolSettings()` - Integration

---

## Future Enhancements
- Settings import/export
- Settings reset to defaults
- Settings search/filter
