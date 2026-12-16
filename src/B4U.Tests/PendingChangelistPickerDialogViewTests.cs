using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using B4U.Views.Dialogs;

namespace B4U.Tests;

public sealed class PendingChangelistPickerDialogViewTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void ChangelistList_OwnsBoundedVerticalScrolling()
    {
        var view = new PendingChangelistPickerDialogView();
        Border viewport = Assert.IsType<Border>(view.FindControl<Border>("ChangelistListViewport"));
        ListBox list = Assert.IsType<ListBox>(view.FindControl<ListBox>("ChangelistList"));
        StackPanel actions = Assert.IsType<StackPanel>(view.FindControl<StackPanel>("DialogActions"));
        ProgressBar loadingBar = Assert.IsType<ProgressBar>(view.FindControl<ProgressBar>("PickerLoadingBar"));

        Assert.Equal(760, view.Width);
        Assert.Equal(420, viewport.MaxHeight);
        Assert.Equal(ScrollBarVisibility.Disabled, ScrollViewer.GetHorizontalScrollBarVisibility(list));
        Assert.Equal(ScrollBarVisibility.Auto, ScrollViewer.GetVerticalScrollBarVisibility(list));
        Assert.Same(viewport.Parent, actions.Parent);
        Assert.True(loadingBar.IsIndeterminate);
        Assert.NotSame(viewport, loadingBar.Parent);
    }
}
