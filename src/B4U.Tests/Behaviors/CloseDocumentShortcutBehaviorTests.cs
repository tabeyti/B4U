using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Xaml.Interactivity;
using B4U.Behaviors;
using System;
using System.Windows.Input;

namespace B4U.Tests.Behaviors;

public sealed class CloseDocumentShortcutBehaviorTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task CtrlW_WhenFocusedDocumentIsRemoved_RestoresHostFocusForNextClose()
    {
        var document = new TextBox();
        var host = new UserControl { Content = document };
        var command = new TestCommand(() => host.Content = new Border());
        Interaction.GetBehaviors(host).Add(new CloseDocumentShortcutBehavior { Command = command });
        var window = new Window { Content = host };

        window.Show();
        window.Activate();

        try
        {
            document.Focus();
            Assert.True(document.IsFocused);

            window.KeyPress(Key.W, RawInputModifiers.Control, PhysicalKey.W, "w");
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.Equal(1, command.ExecutionCount);
            Assert.True(host.IsFocused);

            window.KeyPress(Key.W, RawInputModifiers.Control, PhysicalKey.W, "w");
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.Equal(2, command.ExecutionCount);
            Assert.True(host.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class TestCommand(System.Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public int ExecutionCount { get; private set; }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter)
        {
            ExecutionCount++;
            execute();
        }
    }
}
