using Avalonia.Markup.Xaml;
using ReactiveUI.Avalonia;
using B4U.ViewModels;

namespace B4U.Views;

internal partial class HeaderStatusView : ReactiveUserControl<HeaderStatusViewModel>
{
    public HeaderStatusView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
