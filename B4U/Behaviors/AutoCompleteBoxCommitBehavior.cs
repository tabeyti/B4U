using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Xaml.Interactivity;

namespace B4U.Behaviors;

/// <summary>
/// Behavior that executes a command when an item is selected in an AutoCompleteBox.
/// The selected item text is passed as the command parameter.
/// </summary>
public class AutoCompleteBoxCommitBehavior : Behavior<AutoCompleteBox>
{
    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<AutoCompleteBoxCommitBehavior, ICommand?>(nameof(Command));

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject != null)
        {
            AssociatedObject.SelectionChanged += OnSelectionChanged;
        }
    }

    protected override void OnDetaching()
    {
        base.OnDetaching();
        if (AssociatedObject != null)
        {
            AssociatedObject.SelectionChanged -= OnSelectionChanged;
        }
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (AssociatedObject?.SelectedItem is string selectedText && Command?.CanExecute(selectedText) == true)
        {
            Command.Execute(selectedText);
        }
    }
}
