using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;

namespace B4U.Behaviors;

/// <summary>
/// Executes a command with the double-tapped TreeDataGrid row item as its parameter.
/// </summary>
public sealed class TreeDataGridRowDoubleTapCommandBehavior : Behavior<TreeDataGrid>
{
    /// <summary>
    /// Identifies the <see cref="Command"/> styled property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<TreeDataGridRowDoubleTapCommandBehavior, ICommand?>(nameof(Command));

    /// <summary>
    /// Gets or sets the command invoked for a double-tapped row.
    /// </summary>
    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject is not null)
        {
            AssociatedObject.DoubleTapped += OnDoubleTapped;
        }
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.DoubleTapped -= OnDoubleTapped;
        }

        base.OnDetaching();
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        object? rowItem = FindRowItem(e.Source);
        if (rowItem is null || Command is null || !Command.CanExecute(rowItem))
        {
            return;
        }

        Command.Execute(rowItem);
        e.Handled = true;
    }

    internal static object? FindRowItem(object? eventSource)
    {
        if (eventSource is TreeDataGridRow row)
        {
            return row.DataContext;
        }

        return eventSource is Visual visual
            ? visual.FindAncestorOfType<TreeDataGridRow>()?.DataContext
            : null;
    }
}
