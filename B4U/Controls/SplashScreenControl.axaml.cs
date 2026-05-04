using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace B4U.Controls;

public partial class SplashScreenControl : UserControl
{
    public SplashScreenControl()
    {
        InitializeComponent();
    }
        
    public async Task StartSplashAnimationAsync(CancellationToken cancellationToken = default)
    {
        RootPanel.Classes.Add("splashContent");
        await Task.Delay(TimeSpan.FromSeconds(4), cancellationToken);
        RootPanel.Classes.Remove("splashContent");
        IsVisible = false;
    }
}