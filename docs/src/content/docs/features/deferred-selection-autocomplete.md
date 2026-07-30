# Deferred-Selection AutoCompleteBox

`B4U.UI.Controls.DeferredSelectionAutoCompleteBox` is a reusable Avalonia
`AutoCompleteBox` variant for command bars, path bars, and similar inputs.

## Behavior

- Arrow-key movement changes only the highlighted popup item.
- `Enter` accepts the highlighted item while the popup is open.
- `Escape` cancels the popup selection without changing the text.
- When the popup is closed, `Enter` executes `SubmitCommand`.
- Pointer selection retains the standard `AutoCompleteBox` commit behavior.
- The control reuses the active `AutoCompleteBox` theme, so consumers do not
  need a separate control theme.

## Usage

```xml
<ui:DeferredSelectionAutoCompleteBox
    Text="{Binding Query, Mode=TwoWay}"
    ItemsSource="{Binding Suggestions}"
    IsDropDownOpen="{Binding IsSuggestionPopupOpen, Mode=TwoWay}"
    SubmitCommand="{Binding SubmitCommand}"
    SubmitCommandParameter="{Binding Query}" />
```

The control owns only input and selection semantics. Suggestion retrieval,
filtering, popup state, and application-specific submission remain with the
consumer.
