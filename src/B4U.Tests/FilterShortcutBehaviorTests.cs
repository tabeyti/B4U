using Avalonia.Controls;
using Avalonia.Threading;
using B4U.Behaviors;
using B4U.Views.Tools;

namespace B4U.Tests;

public sealed class FilterShortcutBehaviorTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task ActivateFilter_FocusesAndSelectsConfiguredFilter()
    {
        var textBox = new TextBox { Name = "FilterTextBox" };
        var view = new UserControl { Content = textBox };
        var nameScope = new NameScope();
        nameScope.Register(textBox.Name, textBox);
        NameScope.SetNameScope(view, nameScope);
        FilterShortcutBehavior.SetTargetName(view, textBox.Name);
        var window = new Window { Content = view };

        window.Show();
        window.Activate();

        try
        {
            textBox.Text = "alice";
            view.UpdateLayout();

            Assert.True(FilterShortcutBehavior.ActivateFilter(view));
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.True(textBox.IsFocused);
            Assert.Equal(0, textBox.SelectionStart);
            Assert.Equal(textBox.Text.Length, textBox.SelectionEnd);
        }
        finally
        {
            window.Close();
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void ActivateFilter_ExpandsConfiguredFilterBar()
    {
        var view = new UsersToolView();
        Expander expander = Assert.IsType<Expander>(view.FindControl<Expander>("UserFilterExpander"));
        expander.IsExpanded = false;

        Assert.True(FilterShortcutBehavior.ActivateFilter(view));

        Assert.True(expander.IsExpanded);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task ActivateFilter_CollapsesExpandedBarWhenFilterHasFocus()
    {
        var textBox = new TextBox { Name = "FilterTextBox" };
        var expander = new Expander { Name = "FilterExpander", IsExpanded = true };
        var content = new Grid();
        content.Children.Add(textBox);
        content.Children.Add(expander);
        var view = new UserControl { Content = content };
        var nameScope = new NameScope();
        nameScope.Register(textBox.Name, textBox);
        nameScope.Register(expander.Name, expander);
        NameScope.SetNameScope(view, nameScope);
        FilterShortcutBehavior.SetTargetName(view, textBox.Name);
        FilterShortcutBehavior.SetExpanderName(view, expander.Name);
        var window = new Window { Content = view };

        window.Show();
        window.Activate();

        try
        {
            textBox.Focus();
            Assert.True(textBox.IsKeyboardFocusWithin);

            Assert.True(FilterShortcutBehavior.ActivateFilter(view));
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            Assert.False(expander.IsExpanded);
            Assert.True(view.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void FocusHostFromBackground_FocusesToolWithoutConsumingInteractiveClicks()
    {
        var background = new Border();
        var button = new Button();
        var content = new Grid();
        content.Children.Add(background);
        content.Children.Add(button);
        var view = new UserControl { Content = content, Focusable = true };
        var window = new Window { Content = view };

        window.Show();
        window.Activate();

        try
        {
            Assert.True(FilterShortcutBehavior.FocusHostFromBackground(view, background));
            Assert.True(view.IsFocused);

            Assert.False(FilterShortcutBehavior.FocusHostFromBackground(view, button));
            Assert.True(view.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void ActivateFilter_ReturnsFalseWhenTargetDoesNotExist()
    {
        var host = new UserControl();
        FilterShortcutBehavior.SetTargetName(host, "MissingFilter");

        Assert.False(FilterShortcutBehavior.ActivateFilter(host));
    }
}
