using B4U.Configuration;
using B4U.Models.ContextMenus;

namespace B4U.Services.Base;

public interface IContextMenuSettingsService
{
    ContextMenuSettings Snapshot();

    bool IsVisible(ContextMenuContext context, string commandId, bool defaultVisible = true);

    void SetVisible(ContextMenuSettings settings, ContextMenuContext context, string commandId, bool visible);
}
