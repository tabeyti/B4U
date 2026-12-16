using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace B4U.SplashPreview.Views;

public partial class MainWindow : Window
{
    private CancellationTokenSource? animationCancellation;

    public MainWindow()
    {
        InitializeComponent();
        Opened += OnOpened;
        KeyDown += OnKeyDown;
        PointerPressed += OnPointerPressed;
        Closed += OnClosed;
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        await ReplayAsync();
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter or Key.R)
        {
            await ReplayAsync();
        }
    }

    private async void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        await ReplayAsync();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        animationCancellation?.Cancel();
        animationCancellation?.Dispose();
        animationCancellation = null;
    }

    private async Task ReplayAsync()
    {
        animationCancellation?.Cancel();
        animationCancellation?.Dispose();
        animationCancellation = new CancellationTokenSource();

        Splash.IsVisible = true;

        try
        {
            await Splash.StartSplashAnimationAsync(animationCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            Splash.IsVisible = true;
        }
    }
}
