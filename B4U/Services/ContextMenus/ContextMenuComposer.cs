using System.Collections.Generic;
using Avalonia.Controls;
using B4U.Models.ContextMenus;
using B4U.Services.Base;

namespace B4U.Services.ContextMenus;

public sealed class ContextMenuComposer : IContextMenuComposer
{
    private readonly IContextMenuRegistry _registry;
    private readonly IContextMenuSettingsService _settingsService;

    public ContextMenuComposer(
        IContextMenuRegistry registry,
        IContextMenuSettingsService settingsService)
    {
        _registry = registry;
        _settingsService = settingsService;
    }

    public void Apply(MenuFlyout flyout, object? contextDataContext, IReadOnlyList<object> selectedItems)
    {
        if (!_registry.TryResolveContext(contextDataContext, selectedItems, out ContextMenuContext context))
        {
            return;
        }

        List<object?> filtered = [];
        foreach (object? item in flyout.Items)
        {
            if (item is MenuItem menuItem)
            {
                if (_registry.TryResolveCommandId(context, menuItem, out string commandId))
                {
                    menuItem.Tag = commandId;
                    bool defaultVisible = true;
                    bool isVisible = _settingsService.IsVisible(context, commandId, defaultVisible);
                    if (!isVisible)
                    {
                        continue;
                    }
                }
            }

            filtered.Add(item);
        }

        flyout.Items.Clear();
        foreach (object? item in filtered)
        {
            flyout.Items.Add(item);
        }

        RemoveOrphanSeparators(flyout);
    }

    private static void RemoveOrphanSeparators(MenuFlyout flyout)
    {
        while (flyout.Items.Count > 0 && flyout.Items[0] is Separator)
        {
            flyout.Items.RemoveAt(0);
        }

        while (flyout.Items.Count > 0 && flyout.Items[^1] is Separator)
        {
            flyout.Items.RemoveAt(flyout.Items.Count - 1);
        }

        for (int i = flyout.Items.Count - 2; i >= 0; i--)
        {
            if (flyout.Items[i] is Separator && flyout.Items[i + 1] is Separator)
            {
                flyout.Items.RemoveAt(i + 1);
            }
        }
    }
}
