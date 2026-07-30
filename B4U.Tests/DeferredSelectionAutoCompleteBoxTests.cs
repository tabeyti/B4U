using System;
using System.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Utils;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using B4U.Controls;

namespace B4U.Tests;

/// <summary>
/// Tests deferred path suggestion selection behavior.
/// </summary>
public sealed class DeferredSelectionAutoCompleteBoxTests
{
    [AvaloniaFact]
    public void Control_UsesStandardAutoCompleteBoxTheme()
    {
        var control = new DeferredSelectionAutoCompleteBox();

        Assert.Equal(typeof(AutoCompleteBox), control.StyleKey);
    }

    [Fact]
    public void SelectionChange_DoesNotPublishUntilCommit()
    {
        var inner = new StubSelectionAdapter();
        var adapter = new CommitSelectionAdapter(inner);
        int publishedSelections = 0;
        adapter.SelectionChanged += (_, _) => publishedSelections++;

        inner.MoveSelectionTo("//depot/main");

        Assert.Equal(0, publishedSelections);

        inner.CommitSelection();

        Assert.Equal(1, publishedSelections);
        Assert.Equal("//depot/main", adapter.SelectedItem);
    }

    [Fact]
    public void CanceledSelection_IsNotPublishedByLaterCommitWithoutSelection()
    {
        var inner = new StubSelectionAdapter();
        var adapter = new CommitSelectionAdapter(inner);
        int publishedSelections = 0;
        adapter.SelectionChanged += (_, _) => publishedSelections++;

        inner.MoveSelectionTo("//depot/main");
        inner.CancelSelection();
        inner.SelectedItem = null;
        inner.CommitSelection();

        Assert.Equal(0, publishedSelections);
        Assert.Null(adapter.SelectedItem);
    }

    private sealed class StubSelectionAdapter : ISelectionAdapter
    {
        public object? SelectedItem { get; set; }

        public IEnumerable? ItemsSource { get; set; }

        public event EventHandler<SelectionChangedEventArgs>? SelectionChanged;

        public event EventHandler<RoutedEventArgs>? Commit;

        public event EventHandler<RoutedEventArgs>? Cancel;

        public void HandleKeyDown(KeyEventArgs e)
        {
        }

        public void MoveSelectionTo(object item)
        {
            object? previous = SelectedItem;
            SelectedItem = item;
            SelectionChanged?.Invoke(
                this,
                new SelectionChangedEventArgs(
                    AutoCompleteBox.SelectionChangedEvent,
                    previous is null ? Array.Empty<object>() : new[] { previous },
                    new[] { item }));
        }

        public void CommitSelection()
        {
            Commit?.Invoke(this, new RoutedEventArgs());
        }

        public void CancelSelection()
        {
            Cancel?.Invoke(this, new RoutedEventArgs());
        }
    }
}
