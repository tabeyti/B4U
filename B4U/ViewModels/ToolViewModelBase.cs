using Dock.Model.ReactiveUI.Controls;

namespace B4U.ViewModels;

internal abstract class ToolViewModelBase : Tool
{
    protected ToolViewModelBase(string id, string title)
    {
        Id = id;
        Title = title;
        CanFloat = true;
        CanPin = true;
        CanClose = false;
    }
}
