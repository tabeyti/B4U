using Avalonia.Markup.Xaml;
using ReactiveUI.Avalonia;
using B4U.ViewModels;

namespace B4U.Views;

internal partial class MainWindow : ReactiveWindow<MainWindowViewModel>
{
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
