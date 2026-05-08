using System;
using B4U.Configuration;
using B4U.Models.ContextMenus;
using B4U.Services.Base;

namespace B4U.Services.ContextMenus;

public sealed class ContextMenuSettingsService : IContextMenuSettingsService
{
    private readonly UserSettings _userSettings;

    public ContextMenuSettingsService(UserSettings userSettings)
    {
        _userSettings = userSettings;
    }

    public ContextMenuSettings Snapshot()
    {
        return (_userSettings.ContextMenus ?? new ContextMenuSettings()).Clone();
    }

    public bool IsVisible(ContextMenuContext context, string commandId, bool defaultVisible = true)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return defaultVisible;
        }

        ContextMenuSettings settings = _userSettings.ContextMenus ?? new ContextMenuSettings();
        string contextKey = context.ToString();
        if (!settings.Contexts.TryGetValue(contextKey, out ContextMenuContextSettings? contextSettings))
        {
            return defaultVisible;
        }

        bool hidden = contextSettings.HiddenCommandIds.Exists(id =>
            string.Equals(id, commandId, StringComparison.OrdinalIgnoreCase));
        return !hidden;
    }

    public void SetVisible(ContextMenuSettings settings, ContextMenuContext context, string commandId, bool visible)
    {
        string contextKey = context.ToString();
        if (!settings.Contexts.TryGetValue(contextKey, out ContextMenuContextSettings? contextSettings))
        {
            contextSettings = new ContextMenuContextSettings();
            settings.Contexts[contextKey] = contextSettings;
        }

        contextSettings.HiddenCommandIds.RemoveAll(id =>
            string.Equals(id, commandId, StringComparison.OrdinalIgnoreCase));

        if (!visible)
        {
            contextSettings.HiddenCommandIds.Add(commandId);
        }
    }
}
