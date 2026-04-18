using Avalonia.Markup.Xaml;
using ReactiveUI.Avalonia;
using B4U.ViewModels;
using B4U.Configuration;

namespace B4U.Views;

internal partial class MainWindow : ReactiveWindow<MainWindowViewModel>
{
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        WindowPositionSettings? position = ViewModel?.LayoutSettings.WindowLayout.Position;
        if (position is not null && WindowState == Avalonia.Controls.WindowState.Normal)
        {
            Position = position.ToPixelPoint();
        }
    }

    protected override void OnClosing(Avalonia.Controls.WindowClosingEventArgs e)
    {
        if (ViewModel is not null)
        {
            if (WindowState != Avalonia.Controls.WindowState.Minimized)
            {
                ViewModel.LayoutSettings.WindowLayout.Width = Width;
                ViewModel.LayoutSettings.WindowLayout.Height = Height;
                ViewModel.LayoutSettings.WindowLayout.State = WindowState;
                ViewModel.LayoutSettings.WindowLayout.Position = new WindowPositionSettings
                {
                    X = Position.X,
                    Y = Position.Y
                };
            }

            ViewModel.SaveLayout();
        }

        base.OnClosing(e);
    }
}
