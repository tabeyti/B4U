using System.Collections.Generic;
using Avalonia.Controls;
using B4U.Models.ContextMenus;

namespace B4U.Services.Base;

public interface IContextMenuRegistry
{
    IReadOnlyList<ContextMenuCommandDescriptor> GetCommands(ContextMenuContext context);

    bool TryResolveContext(object? contextDataContext, IReadOnlyList<object> selectedItems, out ContextMenuContext context);

    bool TryResolveCommandId(ContextMenuContext context, MenuItem menuItem, out string commandId);
}
