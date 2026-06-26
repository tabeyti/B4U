# Dialog System Feature

**Status**: Implemented

## Overview

B4Uuses the Ursa Avalonia UI library for dialogs, providing a consistent, maintainable approach to creating and managing dialogs across the application.

---

## Architecture Goals

1. **Consistency**: All dialogs follow the same patterns
2. **Simplicity**: Minimize boilerplate code
3. **Maintainability**: Leverage existing DI and architectural patterns
4. **Flexibility**: Support both simple and complex scenarios
5. **Type Safety**: Strong typing throughout

---

## Ursa Dialog APIs

### Window Dialogs (`Dialog` class)

- `Dialog.ShowModal<TView, TViewModel>` - Modal with built-in buttons
- `Dialog.ShowCustomModal<TView, TViewModel, TResult>` - Custom modal
- `Dialog.ShowCustom<TView, TViewModel>` - Non-modal

### Overlay Dialogs (`OverlayDialog` class)

- `OverlayDialog.ShowModal<TView, TViewModel>` - Modal overlay
- `OverlayDialog.ShowCustomModal<TView, TViewModel, TResult>` - Custom modal overlay
- `OverlayDialog.Show<TView, TViewModel>` - Non-modal overlay

---

## B4UDialog Framework

### DialogViewModelBase

**File:** `B4U/ViewModels/Dialogs/Base/DialogViewModelBase.cs`

Base class for all dialog ViewModels:

```csharp
public abstract class DialogViewModelBase : ViewModelBase, IDialogContext
{
    public event EventHandler<object?>? RequestClose;
    
    public ReactiveCommand<Unit, Unit> OKCommand { get; }
    public ReactiveCommand<Unit, Unit> CancelCommand { get; }
    
    protected virtual Task OnOKAsync() { Close(true); return Task.CompletedTask; }
    protected virtual Task OnCancelAsync() { Close(false); return Task.CompletedTask; }
    protected virtual Task<bool> ValidateAsync() => Task.FromResult(true);
    protected virtual Task<bool> CanCancelAsync() => Task.FromResult(true);
    
    protected void Close(object? result = null) => RequestClose?.Invoke(this, result);
}
```

### IDialogService

**File:** `B4U/Services/Base/IDialogService.cs`

```csharp
public interface IDialogService
{
    Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null);
    Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null);
    Task ShowOverlayModalAsync<TView, TViewModel>(TViewModel viewModel, string? hostId = null);
    Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, string? hostId = null);
    
    // Quick methods
    Task<bool> ShowConfirmationAsync(string message, string title = "Confirm");
    Task ShowMessageAsync(string message, string title = "Information");
    Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null);
}
```

---

## Critical: Ursa API Usage

**IMPORTANT**: B4Udialogs use `IDialogContext` via `DialogViewModelBase`. Ursa provides two sets of APIs:

| API | Control | Use Case |
|-----|---------|----------|
| `ShowModal` | `DefaultDialogWindow` | Built-in OK/Cancel buttons - **DO NOT USE** |
| `ShowCustomModal` | `DialogWindow` | Subscribes to `IDialogContext.RequestClose` - **ALWAYS USE** |

Using the wrong API causes the app to freeze after dialog close because `DefaultDialogWindow` doesn't handle `IDialogContext`.

---

## Adding a New Dialog

1. **Create ViewModel** in `B4U/ViewModels/Dialogs/`
2. **Create View** in `B4U/Views/Dialogs/`
3. **Add to IDialogService**
4. **Implement in DialogService**
5. **Call from ViewModel**

See [Adding a Dialog](../development/adding-a-dialog.md) for detailed instructions.

---

## Future Enhancements
- Dialog animation transitions
- Dialog stacking/queuing
- Keyboard navigation improvements

---

## Owner-Relative Initial Sizing

For dialogs opened through `DialogService`, the simplest way to enforce initial sizing as a ratio of screen size is to apply a view behavior on the dialog `UserControl`.

### Behavior

**File:** `B4U/Behaviors/DialogHostRelativeSizeBehavior.cs`

- Applies `Width` and `Height` once, when the dialog view is attached.
- Uses `TopLevel.GetTopLevel(view)` and sizes against the current monitor `WorkingArea` via `Screens.ScreenFromWindow(...)` (with window-size fallback).
- Supports:
  - `WidthRatio`
  - `HeightRatio`
  - `MinWidth`
  - `MinHeight`

### Test Bed: Reconcile Dialog

**File:** `B4U/Views/Dialogs/ReconcileDialogView.axaml`

```xml
<Interaction.Behaviors>
    <behav:DialogHostRelativeSizeBehavior WidthRatio="0.92"
                                          HeightRatio="0.86"
                                          MinWidth="960"
                                          MinHeight="620"/>
</Interaction.Behaviors>
```

This keeps `DialogService` clean while making ratio sizing opt-in per dialog and easy to tune.

---

## Settings Dialog Page Composition

**Files:**

- `B4U/Views/Dialogs/SettingsDialogView.axaml`
- `B4U/Views/Dialogs/Settings/*SettingsPageView.axaml`

The application settings dialog keeps the shared dialog chrome, sidebar navigation, selected-page header, page visibility, and Save/Cancel controls in `SettingsDialogView.axaml`. Individual settings sections live as separate passive page controls under `B4U/Views/Dialogs/Settings/`.

Each page control derives from `ReactiveUserControl<SettingsDialogViewModel>` and binds directly to the shared settings dialog ViewModel. A page owns only its section layout. New settings sections should be added as a new page control, then hosted from the scroll body in `SettingsDialogView.axaml`.
