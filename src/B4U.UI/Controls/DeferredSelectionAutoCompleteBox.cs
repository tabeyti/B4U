using System;
using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Utils;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace B4U.UI.Controls;

/// <summary>
/// An autocomplete box whose popup selection is applied only when the selection adapter commits it.
/// </summary>
public sealed class DeferredSelectionAutoCompleteBox : AutoCompleteBox
{
    /// <summary>
    /// Defines the command executed when Enter is pressed without an open suggestion popup.
    /// </summary>
    public static readonly StyledProperty<ICommand?> SubmitCommandProperty =
        AvaloniaProperty.Register<DeferredSelectionAutoCompleteBox, ICommand?>(nameof(SubmitCommand));

    /// <summary>
    /// Defines the parameter passed to <see cref="SubmitCommand"/>.
    /// </summary>
    public static readonly StyledProperty<object?> SubmitCommandParameterProperty =
        AvaloniaProperty.Register<DeferredSelectionAutoCompleteBox, object?>(nameof(SubmitCommandParameter));

    /// <summary>
    /// Gets or sets the command executed when Enter is pressed without an open suggestion popup.
    /// </summary>
    public ICommand? SubmitCommand
    {
        get => GetValue(SubmitCommandProperty);
        set => SetValue(SubmitCommandProperty, value);
    }

    /// <summary>
    /// Gets or sets the parameter passed to <see cref="SubmitCommand"/>.
    /// </summary>
    public object? SubmitCommandParameter
    {
        get => GetValue(SubmitCommandParameterProperty);
        set => SetValue(SubmitCommandParameterProperty, value);
    }

    /// <inheritdoc/>
    protected override Type StyleKeyOverride => typeof(AutoCompleteBox);

    /// <inheritdoc/>
    protected override ISelectionAdapter? GetSelectionAdapterPart(INameScope nameScope)
    {
        ISelectionAdapter? adapter = base.GetSelectionAdapterPart(nameScope);
        return adapter is null ? null : new CommitSelectionAdapter(adapter);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        bool wasSuggestionPopupOpen = IsDropDownOpen;
        base.OnKeyDown(e);

        if (e.Key != Key.Enter || wasSuggestionPopupOpen || e.Handled)
        {
            return;
        }

        ICommand? command = SubmitCommand;
        object? parameter = SubmitCommandParameter;
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
            e.Handled = true;
        }
    }
}

internal sealed class CommitSelectionAdapter : ISelectionAdapter
{
    private readonly ISelectionAdapter _inner;
    private SelectionChangedEventArgs? _pendingSelectionChange;

    public CommitSelectionAdapter(ISelectionAdapter inner)
    {
        _inner = inner;
        _inner.SelectionChanged += OnInnerSelectionChanged;
        _inner.Commit += OnInnerCommit;
        _inner.Cancel += OnInnerCancel;
    }

    public object? SelectedItem
    {
        get => _inner.SelectedItem;
        set => _inner.SelectedItem = value;
    }

    public IEnumerable? ItemsSource
    {
        get => _inner.ItemsSource;
        set => _inner.ItemsSource = value;
    }

    public event EventHandler<SelectionChangedEventArgs>? SelectionChanged;

    public event EventHandler<RoutedEventArgs>? Commit;

    public event EventHandler<RoutedEventArgs>? Cancel;

    public void HandleKeyDown(KeyEventArgs e)
    {
        _inner.HandleKeyDown(e);
    }

    private void OnInnerSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _pendingSelectionChange = e;
    }

    private void OnInnerCommit(object? sender, RoutedEventArgs e)
    {
        SelectionChangedEventArgs? selectionChange = _pendingSelectionChange;
        if (selectionChange is null && SelectedItem is not null)
        {
            selectionChange = CreateSelectionChange(SelectedItem);
        }

        _pendingSelectionChange = null;

        if (selectionChange is not null)
        {
            SelectionChanged?.Invoke(this, selectionChange);
        }

        Commit?.Invoke(this, e);
    }

    private void OnInnerCancel(object? sender, RoutedEventArgs e)
    {
        _pendingSelectionChange = null;
        Cancel?.Invoke(this, e);
    }

    private static SelectionChangedEventArgs CreateSelectionChange(object selectedItem)
    {
        return new SelectionChangedEventArgs(
            AutoCompleteBox.SelectionChangedEvent,
            Array.Empty<object>(),
            new[] { selectedItem });
    }
}
