# Adding a New Dialog

This guide walks through creating a new dialog in B4Uusing the Ursa dialog system.

## Overview

B4Uuses Ursa's dialog system with a custom `DialogViewModelBase` that implements `IDialogContext`. All dialogs follow this pattern.

## Step-by-Step

### 1. Create the ViewModel

Create `YourDialogViewModel.cs` in `src/B4U/ViewModels/Dialogs/`:

```csharp
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Dialogs;

public partial class YourDialogViewModel : DialogViewModelBase
{
    [Reactive] private string _name = string.Empty;
    [Reactive] private string _description = string.Empty;
    
    public YourDialogViewModel()
    {
        Title = "Your Dialog";
    }
    
    protected override async Task<bool> ValidateAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            // Show validation error
            return false;
        }
        return true;
    }
    
    protected override async Task OnOKAsync()
    {
        // Save logic here
        
        await base.OnOKAsync(); // This closes the dialog
    }
    
    protected override async Task OnCancelAsync()
    {
        // Cleanup if needed
        
        await base.OnCancelAsync(); // This closes the dialog
    }
}
```

### 2. Create the View

Create `YourDialogView.axaml` in `src/B4U/Views/Dialogs/`:

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:B4U.ViewModels.Dialogs"
             x:Class="B4U.Views.Dialogs.YourDialogView"
             x:DataType="vm:YourDialogViewModel"
             Width="400">
    
    <StackPanel Spacing="12" Margin="16">
        <TextBox Text="{Binding Name}" Watermark="Name" />
        <TextBox Text="{Binding Description}" Watermark="Description" />
        
        <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Spacing="8">
            <Button Content="Cancel" Command="{Binding CancelCommand}" />
            <Button Content="OK" Command="{Binding OKCommand}" Classes="accent" />
        </StackPanel>
    </StackPanel>
</UserControl>
```

Create `YourDialogView.axaml.cs`:

```csharp
using Avalonia.ReactiveUI;
using B4U.ViewModels.Dialogs;

namespace B4U.Views.Dialogs;

public partial class YourDialogView : ReactiveUserControl<YourDialogViewModel>
{
    public YourDialogView()
    {
        InitializeComponent();
    }
}
```

### 3. Add to DialogService

In `IDialogService.cs`:

```csharp
Task<YourDialogResult?> ShowYourDialogAsync(string? initialName = null);
```

In `DialogService.cs`:

```csharp
public async Task<YourDialogResult?> ShowYourDialogAsync(string? initialName = null)
{
    var vm = new YourDialogViewModel { Name = initialName ?? string.Empty };
    var view = new YourDialogView { DataContext = vm };
    
    var result = await ShowOverlayModalAsync(view, vm);
    
    if (result == DialogResult.OK)
    {
        return new YourDialogResult(vm.Name, vm.Description);
    }
    
    return null;
}
```

### 4. Use the Dialog

From a ViewModel:

```csharp
var result = await _dialogService.ShowYourDialogAsync();
if (result != null)
{
    // User clicked OK
    ProcessResult(result);
}
```

## Important: Ursa API Usage

**CRITICAL**: Always use `ShowCustomModal` variants, not `ShowModal`:

| Don't Use | Use Instead |
| --- | --- |
| `Dialog.ShowModal` | `Dialog.ShowCustomModal` |
| `OverlayDialog.ShowModal` | `OverlayDialog.ShowCustomModal` |

The `DialogService` methods already use the correct variants internally.

## Base Class Features

`DialogViewModelBase` provides:

- `OKCommand` - Calls `ValidateAsync()` then `OnOKAsync()`
- `CancelCommand` - Calls `CanCancelAsync()` then `OnCancelAsync()`
- `Title` property
- `IDialogContext` implementation for Ursa

## Ursa Form Layout

Ursa `Form` and `FormItem` controls use the shared override in `src/B4U.UI/Styles/Controls/Ursa.Form.axaml`.
Form items and their content presenters stretch horizontally by default, so dialog fields should rely on the
container width instead of adding per-field `MinWidth` workarounds.

## Checklist

- [ ] ViewModel extends `DialogViewModelBase`
- [ ] View extends `ReactiveUserControl<TViewModel>`
- [ ] Uses `OKCommand` and `CancelCommand` from base
- [ ] Overrides `OnOKAsync()` for save logic
- [ ] Calls `base.OnOKAsync()` / `base.OnCancelAsync()` to close
- [ ] Added method to `IDialogService` and `DialogService`
- [ ] Uses `ShowCustomModal` variants (via DialogService)
