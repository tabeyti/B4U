using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using B4U.UI.Controls;

namespace B4U.Tests;

public sealed class CustomizeableToolBarTests
{
    [AvaloniaFact]
    public void MoveItem_ReordersMutableSourceAndRaisesNotification()
    {
        TestItem first = new("first");
        TestItem second = new("second");
        TestItem third = new("third");
        ObservableCollection<TestItem> items = [first, second, third];
        CustomizeableToolBar toolbar = new()
        {
            ItemsSource = items
        };

        CustomizeableToolBarItemReorderedEventArgs? notification = null;
        toolbar.ItemReordered += (_, args) => notification = args;

        bool moved = toolbar.MoveItem(0, 2);

        Assert.True(moved);
        Assert.Equal([second, third, first], items);
        Assert.NotNull(notification);
        Assert.Same(first, notification.Item);
        Assert.Equal(0, notification.OldIndex);
        Assert.Equal(2, notification.NewIndex);
    }

    [AvaloniaFact]
    public void MoveItem_RejectsFixedItem()
    {
        TestItem fixedItem = new("fixed", canReorder: false);
        TestItem movableItem = new("movable");
        ObservableCollection<TestItem> items = [fixedItem, movableItem];
        CustomizeableToolBar toolbar = new()
        {
            ItemsSource = items
        };

        bool moved = toolbar.MoveItem(0, 1);

        Assert.False(moved);
        Assert.Equal([fixedItem, movableItem], items);
    }

    [AvaloniaFact]
    public void SetItemVisibility_UpdatesHideableItem()
    {
        TestItem item = new("item");
        CustomizeableToolBar toolbar = new();
        CustomizeableToolBarItemVisibilityChangedEventArgs? notification = null;
        toolbar.ItemVisibilityChanged += (_, args) => notification = args;

        bool changed = toolbar.SetItemVisibility(item, false);

        Assert.True(changed);
        Assert.False(item.IsToolbarVisible);
        Assert.NotNull(notification);
        Assert.Same(item, notification.Item);
        Assert.False(notification.IsVisible);
    }

    [AvaloniaFact]
    public void CancelCustomization_RestoresOrderAndVisibility()
    {
        TestItem first = new("first");
        TestItem second = new("second");
        ObservableCollection<TestItem> items = [first, second];
        CustomizeableToolBar toolbar = new()
        {
            ItemsSource = items,
            IsEditing = true
        };

        toolbar.MoveItem(0, 1);
        toolbar.SetItemVisibility(first, false);
        toolbar.CancelCustomization();

        Assert.Equal([first, second], items);
        Assert.True(first.IsToolbarVisible);
        Assert.False(toolbar.IsEditing);
    }

    [AvaloniaFact]
    public void ExpandedState_OpensPopupForConfiguredVerticalToolbar()
    {
        CustomizeableToolBar toolbar = CreateExpandableToolbar();

        toolbar.IsExpanded = true;

        Assert.True(toolbar.IsExpanded);
        Assert.True(toolbar.IsExpansionPopupOpen);
    }

    [AvaloniaFact]
    public void Editing_CollapsesExpandedToolbarImmediately()
    {
        CustomizeableToolBar toolbar = CreateExpandableToolbar();
        toolbar.IsExpanded = true;

        toolbar.IsEditing = true;

        Assert.False(toolbar.IsExpanded);
        Assert.False(toolbar.IsExpansionPopupOpen);
    }

    [AvaloniaFact]
    public void ExpansionHost_GrowsFromCompactRailWidthToExpandedWidth()
    {
        CustomizeableToolBarExpansionHost host = new()
        {
            CollapsedExtent = 84,
            ExpandedExtent = 320
        };

        Assert.Equal(84, host.Width);

        host.IsExpanded = true;

        Assert.Equal(320, host.Width);
        Assert.True(host.ClipToBounds);
    }

    [AvaloniaFact]
    public void ExpansionItemsControl_OwnsToolbarHoverIndicatorProperties()
    {
        TimeSpan duration = TimeSpan.FromMilliseconds(275);
        CustomizeableToolBarExpansionItemsControl itemsControl = new()
        {
            IsHoverIndicatorEnabled = false,
            HoverIndicatorDuration = duration
        };

        Assert.False(itemsControl.IsHoverIndicatorEnabled);
        Assert.Equal(duration, itemsControl.HoverIndicatorDuration);
        Assert.Same(
            CustomizeableToolBar.IsHoverIndicatorEnabledProperty,
            CustomizeableToolBarExpansionItemsControl.IsHoverIndicatorEnabledProperty);
        Assert.Same(
            CustomizeableToolBar.HoverIndicatorDurationProperty,
            CustomizeableToolBarExpansionItemsControl.HoverIndicatorDurationProperty);
    }

    [AvaloniaFact]
    public void HoverIndicator_ShowImmediatelySetsFinalGeometryWithoutFade()
    {
        CustomizeableToolBarHoverIndicator indicator = new()
        {
            AnimationDuration = TimeSpan.FromSeconds(1)
        };
        Rect bounds = new(12, 18, 240, 36);

        indicator.ShowImmediately(bounds);

        Assert.Equal(1, indicator.Opacity);
        Assert.Equal(bounds.Width, indicator.Width);
        Assert.Equal(bounds.Height, indicator.Height);
    }

    [AvaloniaFact]
    public void ExpansionItemsControl_PreservesHoverIndicatorAcrossVisualReattach()
    {
        CustomizeableToolBarHoverIndicator indicator = null!;
        CustomizeableToolBarExpansionItemsControl itemsControl = new()
        {
            Template = new FuncControlTemplate<CustomizeableToolBarExpansionItemsControl>((_, nameScope) =>
            {
                indicator = new CustomizeableToolBarHoverIndicator();
                nameScope.Register(CustomizeableToolBarExpansionItemsControl.HoverIndicatorPartName, indicator);
                return new Border { Child = indicator };
            })
        };
        Window window = new() { Content = itemsControl };

        window.Show();
        itemsControl.ApplyTemplate();
        Assert.Same(indicator, itemsControl.HoverIndicator);

        window.Content = null;
        Assert.Same(indicator, itemsControl.HoverIndicator);

        window.Content = itemsControl;
        itemsControl.ApplyTemplate();
        Assert.Same(indicator, itemsControl.HoverIndicator);

        window.Close();
    }

    private static CustomizeableToolBar CreateExpandableToolbar()
    {
        return new CustomizeableToolBar
        {
            Orientation = Orientation.Vertical,
            ExpansionMode = CustomizeableToolBarExpansionMode.OverlayOnHover,
            ExpandedItemTemplate = new FuncDataTemplate<TestItem>((_, _) => new Border())
        };
    }

    private sealed class TestItem : ICustomizeableToolBarItem
    {
        public TestItem(string key, bool canHide = true, bool canReorder = true)
        {
            CustomizationKey = key;
            CanHide = canHide;
            CanReorder = canReorder;
        }

        public string CustomizationKey { get; }

        public bool IsToolbarVisible { get; set; } = true;

        public bool CanHide { get; }

        public bool CanReorder { get; }
    }
}
