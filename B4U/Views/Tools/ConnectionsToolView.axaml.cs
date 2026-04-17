using Avalonia.Markup.Xaml;
using ReactiveUI.Avalonia;
using B4U.ViewModels.Tools;

namespace B4U.Views.Tools;

internal partial class ConnectionsToolView : ReactiveUserControl<ConnectionsToolViewModel>
{
    public ConnectionsToolView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
