using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace B4U.UI.Controls;

/// <summary>
/// Lays out toolbar items and moves overflowing items into the toolbar overflow panel.
/// </summary>
public class ToolBarPanel : StackPanel
{
    private ToolBar? _parent;
    private Panel? _overflowPanel;

    private Panel? OverflowPanel => _overflowPanel ??= ParentToolBar?.OverflowPanel;
    private ToolBar? ParentToolBar => _parent ??= TemplatedParent as ToolBar;

    static ToolBarPanel()
    {
        OrientationProperty.OverrideDefaultValue<ToolBarPanel>(Orientation.Horizontal);
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);

        _parent = TemplatedParent as ToolBar;
        if (_parent is null)
        {
            return;
        }

        this[!OrientationProperty] = _parent[!ToolBar.OrientationProperty];
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        List<Control>? logicalChildren = ParentToolBar?.GetLogicalChildren().OfType<Control>().ToList();
        if (logicalChildren is null)
        {
            return default;
        }

        Size size = default;
        bool horizontal = Orientation == Orientation.Horizontal;
        bool hasVisibleChildren = false;

        foreach (Control control in logicalChildren)
        {
            OverflowMode mode = ToolBar.GetOverflowMode(control);
            control.Measure(availableSize);

            if (mode == OverflowMode.Always)
            {
                ToolBar.SetIsOverflowItem(control, true);
                continue;
            }

            if (mode == OverflowMode.Never && control.IsVisible)
            {
                AddControlSize(ref size, control, horizontal, hasVisibleChildren);
                hasVisibleChildren = true;
                ToolBar.SetIsOverflowItem(control, false);
            }
        }

        bool isOverflow = false;
        foreach (Control control in logicalChildren)
        {
            if (ToolBar.GetOverflowMode(control) != OverflowMode.AsNeeded)
            {
                continue;
            }

            if (isOverflow)
            {
                ToolBar.SetIsOverflowItem(control, true);
                continue;
            }

            bool fits = horizontal
                ? size.Width + NextSpacing(hasVisibleChildren) + control.DesiredSize.Width <= availableSize.Width
                : size.Height + NextSpacing(hasVisibleChildren) + control.DesiredSize.Height <= availableSize.Height;

            if (fits)
            {
                AddControlSize(ref size, control, horizontal, hasVisibleChildren);
                hasVisibleChildren = true;
                ToolBar.SetIsOverflowItem(control, false);
            }
            else
            {
                isOverflow = true;
                ToolBar.SetIsOverflowItem(control, true);
            }
        }

        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        List<Control>? logicalChildren = ParentToolBar?.GetLogicalChildren().OfType<Control>().ToList();
        if (logicalChildren is null)
        {
            return finalSize;
        }

        bool overflow = false;
        for (int i = 0; i < logicalChildren.Count; i++)
        {
            Control child = logicalChildren[i];
            if (child is ToolBarSeparator separator)
            {
                separator.IsVisible = true;
            }

            bool isItemOverflow = ToolBar.GetIsOverflowItem(child);
            overflow |= isItemOverflow;

            if (Children.Contains(child))
            {
                if (isItemOverflow)
                {
                    Children.Remove(child);
                    OverflowPanel?.Children.Insert(FindPreviousOverflowIndex(logicalChildren, i) + 1, child);
                }
            }
            else if (OverflowPanel?.Children.Contains(child) == true && !isItemOverflow)
            {
                OverflowPanel.Children.Remove(child);
                Children.Insert(FindPreviousInlineIndex(logicalChildren, i) + 1, child);
            }
        }

        if (Children.LastOrDefault() is ToolBarSeparator inlineSeparator)
        {
            inlineSeparator.IsVisible = false;
        }

        if (OverflowPanel?.Children.FirstOrDefault() is ToolBarSeparator overflowSeparator)
        {
            overflowSeparator.IsVisible = false;
        }

        if (ParentToolBar is not null)
        {
            ParentToolBar.HasOverflowItems = overflow;
        }

        return base.ArrangeOverride(finalSize);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        List<Control>? overflowChildren = OverflowPanel?.Children.ToList();
        if (overflowChildren is not null)
        {
            OverflowPanel?.Children.Clear();
            Children.AddRange(overflowChildren);
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void AddControlSize(ref Size size, Control control, bool horizontal, bool hasPreviousVisibleSibling)
    {
        double spacing = NextSpacing(hasPreviousVisibleSibling);
        size = horizontal
            ? size.WithWidth(size.Width + spacing + control.DesiredSize.Width)
                .WithHeight(Math.Max(size.Height, control.DesiredSize.Height))
            : size.WithHeight(size.Height + spacing + control.DesiredSize.Height)
                .WithWidth(Math.Max(size.Width, control.DesiredSize.Width));
    }

    private double NextSpacing(bool hasPreviousVisibleSibling) => hasPreviousVisibleSibling ? Spacing : 0;

    private int FindPreviousOverflowIndex(IReadOnlyList<Control> logicalChildren, int currentIndex)
    {
        for (int i = currentIndex - 1; i >= 0; i--)
        {
            int index = OverflowPanel?.Children.IndexOf(logicalChildren[i]) ?? -1;
            if (index >= 0)
            {
                return index;
            }
        }

        return -1;
    }

    private int FindPreviousInlineIndex(IReadOnlyList<Control> logicalChildren, int currentIndex)
    {
        for (int i = currentIndex - 1; i >= 0; i--)
        {
            int index = Children.IndexOf(logicalChildren[i]);
            if (index >= 0)
            {
                return index;
            }
        }

        return -1;
    }
}
