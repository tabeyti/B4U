using System.Collections.Generic;
using Avalonia.Controls;

namespace B4U.Services.Base;

public interface IWorkspaceContextMenuService
{
    MenuFlyout BuildFor(object? contextDataContext, IReadOnlyList<object> selectedItems);
}
