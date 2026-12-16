using Avalonia.Controls;
using Avalonia.Threading;
using B4U.Behaviors;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace B4U.Tests.Behaviors;

public sealed class ToolActivationFocusBehaviorTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task RequestFocus_FocusesFilterHostWithinActivatedTool()
    {
        var activatedTool = new TestToolViewModel();
        var toolView = new TestToolView { ViewModel = activatedTool };
        FilterShortcutBehavior.SetTargetName(toolView, "FilterTextBox");
        var dockHost = new Grid();
        dockHost.Children.Add(toolView);
        var window = new Window { Content = dockHost };

        window.Show();
        window.Activate();

        try
        {
            ToolActivationFocusBehavior.RequestFocus(dockHost, activatedTool);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.True(toolView.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task RequestFocus_IgnoresDockWrapperWithActivatedDataContext()
    {
        var activatedTool = new TestToolViewModel();
        var previousTool = new TestToolViewModel();
        var previousView = new TestToolView { ViewModel = previousTool };
        FilterShortcutBehavior.SetTargetName(previousView, "PreviousFilterTextBox");

        var dockWrapper = new UserControl
        {
            DataContext = activatedTool,
            Focusable = true,
            Content = previousView
        };
        var dockHost = new Grid();
        dockHost.Children.Add(dockWrapper);
        var window = new Window { Content = dockHost };

        window.Show();
        window.Activate();

        try
        {
            ToolActivationFocusBehavior.RequestFocus(dockHost, activatedTool);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(dockWrapper.IsFocused);
            Assert.False(previousView.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class TestToolViewModel : ReactiveObject;

    private sealed class TestToolView : ReactiveUserControl<TestToolViewModel>
    {
        public TestToolView()
        {
            Content = new Border();
        }
    }
}
