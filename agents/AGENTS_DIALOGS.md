# B4U Agent Guide: Dialogs

Load this file when work touches dialogs, modals, confirmations with custom UI, Ursa, `DialogService`, or dialog ViewModels.

## Ursa dialog system

- All dialog ViewModels inherit from `DialogViewModelBase` at `src/B4U/ViewModels/Dialogs/Base/DialogViewModelBase.cs`.
- `DialogViewModelBase` implements `IDialogContext` for Ursa integration.
- `IDialogContext` provides the `RequestClose` event and `Close()` method.
- Use inherited `OKCommand` and `CancelCommand` from the base class.
- Do not create separate Save/Cancel commands.
- Override `OnOKAsync()` for save or confirm logic.
- Override `OnCancelAsync()` for cancel or cleanup logic.
- Always call `base.OnOKAsync()` or `base.OnCancelAsync()` so the dialog closes correctly.
- Override `ValidateAsync()` for custom validation before OK.
- Override `CanCancelAsync()` if cancellation needs confirmation.
- Dialog views must be `UserControl`, not `Window`.
- Dialog views derive from `ReactiveUserControl<TViewModel>`.
- Use `IDialogService` to show dialogs.
- Do not use raw `Interaction<TIn,TOut>` for dialogs. Reserve interactions for simple confirmations or non-dialog flows.

## Adding a new dialog

1. Create `YourDialogViewModel : DialogViewModelBase` in `src/B4U/ViewModels/Dialogs/`.
2. Create `YourDialogView : ReactiveUserControl<YourDialogViewModel>` in `src/B4U/Views/Dialogs/`.
3. Override `OnOKAsync()` and/or `OnCancelAsync()` for custom behavior.
4. Add `ShowYourDialogAsync()` to `IDialogService` and `DialogService`.
5. Call the dialog through `_dialogService.ShowYourDialogAsync()` from ViewModels.

## Bounded list dialogs

- For dialogs with potentially long lists, constrain the list viewport rather than setting a fixed or relative height on the dialog root.
- Keep action buttons in a sibling footer outside the scrollable list so they remain visible.
- Set the list's vertical scrollbar visibility explicitly.
- Use `DialogHostRelativeSizeBehavior` only when the entire dialog genuinely needs screen-relative sizing, not as a workaround for list growth.

## Ursa API usage: critical

All B4U dialogs use `IDialogContext` through `DialogViewModelBase`.

Ursa provides two API families:

- `Dialog.ShowModal` / `OverlayDialog.ShowModal`: uses `DefaultDialogWindow` / `DefaultDialogControl` with built-in OK/Cancel buttons. Do not use for custom dialogs.
- `Dialog.ShowCustomModal` / `OverlayDialog.ShowCustomModal`: uses `DialogWindow` / `CustomDialogControl`, which subscribes to `IDialogContext.RequestClose`. Always use for B4U dialogs.

The `DialogService` methods, such as `ShowModalAsync` and `ShowOverlayModalAsync`, already use the correct `ShowCustomModal` / `ShowCustom` variants internally.

Using the wrong Ursa API causes the app to freeze after dialog close because `DefaultDialogWindow` does not handle `IDialogContext`.
