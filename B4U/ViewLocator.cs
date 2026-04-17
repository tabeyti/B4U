using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Dock.Model.Core;
using ReactiveUI;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.Views;
using B4U.Views.Tools;

namespace B4U;

internal sealed class ViewLocator : IDataTemplate
{
    private static readonly Dictionary<Type, Func<Control>> ViewFactories = new()
    {
        [typeof(HeaderStatusViewModel)] = static () => new HeaderStatusView(),
        [typeof(ConnectionsToolViewModel)] = static () => new ConnectionsToolView(),
        [typeof(PendingToolViewModel)] = static () => new PendingToolView(),
        [typeof(DiffToolViewModel)] = static () => new DiffToolView(),
    };

    public Control? Build(object? data)
    {
        if (data is null)
        {
            return null;
        }

        return ViewFactories.TryGetValue(data.GetType(), out Func<Control>? factory)
            ? factory()
            : new TextBlock { Text = $"No view mapped for {data.GetType().Name}" };
    }

    public bool Match(object? data)
    {
        return data is ReactiveObject || data is IDockable;
    }
}
