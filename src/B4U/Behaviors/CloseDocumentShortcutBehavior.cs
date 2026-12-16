using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Xaml.Interactivity;
using System.Windows.Input;

namespace B4U.Behaviors;

/// <summary>
/// Handles Ctrl+W for a document host and restores keyboard focus after the active document closes.
/// </summary>
public sealed class CloseDocumentShortcutBehavior : Behavior<Control>
{
    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<CloseDocumentShortcutBehavior, ICommand?>(nameof(Command));

    /// <summary>
    /// Gets or sets the command that closes the active document.
    /// </summary>
    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject is not Control host)
        {
            return;
        }

        host.Focusable = true;
        host.IsTabStop = false;
        host.AddHandler(
            InputElement.KeyDownEvent,
            OnKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    protected override void OnDetaching()
    {
        AssociatedObject?.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        base.OnDetaching();
    }

    private void OnKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key != Key.W || !args.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        ICommand? command = Command;
        if (command == null || !command.CanExecute(null))
        {
            return;
        }

        args.Handled = true;
        command.Execute(null);

        Dispatcher.UIThread.Post(RestoreHostFocus, DispatcherPriority.Input);
    }

    private void RestoreHostFocus()
    {
        Control? host = AssociatedObject;
        if (host is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
        {
            host.Focus();
        }
    }
}
