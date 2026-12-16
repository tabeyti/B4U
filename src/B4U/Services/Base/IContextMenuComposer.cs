using System.Collections.Generic;
using Avalonia.Controls;

namespace B4U.Services.Base;

public interface IContextMenuComposer
{
    void Apply(MenuFlyout flyout, object? contextDataContext, IReadOnlyList<object> selectedItems);
}
