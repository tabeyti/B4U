using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Interactivity;
using ReactiveUI.Avalonia;
using ReactiveUI;
using System;
using Avalonia.Input;
using B4U.Configurations;
using B4U.Services.Base;
using B4U.ViewModels;
using Splat;

namespace B4U.Views;

public partial class MainWindow : ReactiveWindow<MainWindowViewModel>
{
    private WindowNotificationManager? _manager;
    private bool _isCtrlTabHeld;
    private readonly ITrayWindowService? _trayWindowService;

    public MainWindow()
    {
        InitializeComponent();
        _trayWindowService = Locator.Current.GetService<ITrayWindowService>();

        // If design code is using this file, ignore ViewModel usage so that previewer works
        if (Design.IsDesignMode) return;

        this.WhenActivated(d =>
        {
            // Register our window with the user message notify interaction do display the popup.
            d(ViewModel!.NotificationService.NotifyInteraction.RegisterHandler(DoNotify));
            // Register our view model's application shutdown interaction
            d(ViewModel!.ApplicationShutdownInteraction.RegisterHandler(DoApplicationShutdown));
            d(ViewModel!.PathBarViewModel.FocusPathBarInteraction.RegisterHandler(DoFocusPathBar));
        });
        
        // Handle keyboard events in the tunnel phase so tool switcher hotkeys are
        // processed before focused controls consume arrows/tab.
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);

        PropertyChanged += (_, args) =>
        {
            if (args.Property == Window.WindowStateProperty)
            {
                _trayWindowService?.HandleWindowStateChanged(this);
            }
        };
    }
    
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel == null) return;
        
        var switcher = ViewModel.ToolSwitcher;
        
        // Ctrl+Tab to open/navigate tool switcher
        if (e.Key == Key.Tab && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            
            if (!switcher.IsOpen)
            {
                // Open the switcher
                switcher.Open();
                ToolSwitcherOverlay.EnsureFocus();
                _isCtrlTabHeld = true;
            }
            else
            {
                // Navigate within the switcher
                if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                {
                    switcher.SelectPrevious();
                }
                else
                {
                    switcher.SelectNext();
                }
            }
        }
        else if (!switcher.IsOpen && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            if (e.Key == Key.Left)
            {
                switcher.NavigateBackward();
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                switcher.NavigateForward();
                e.Handled = true;
            }
        }
        // Arrow keys to navigate when switcher is open
        else if (switcher.IsOpen)
        {
            if (e.Key == Key.Down)
            {
                switcher.SelectNext();
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                switcher.SelectPrevious();
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                switcher.FocusToolsPane();
                e.Handled = true;
            }
            else if (e.Key == Key.Left)
            {
                switcher.FocusLayoutsPane();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                switcher.ConfirmSelectionCommand.Execute().Subscribe();
                _isCtrlTabHeld = false;
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                switcher.CancelCommand.Execute().Subscribe();
                _isCtrlTabHeld = false;
                e.Handled = true;
            }
        }
    }
    
    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (ViewModel == null) return;
        
        var switcher = ViewModel.ToolSwitcher;
        
        // When Ctrl is released while switcher is open, confirm selection
        if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl)
        {
            if (switcher.IsOpen && _isCtrlTabHeld)
            {
                switcher.ConfirmSelectionCommand.Execute().Subscribe();
                _isCtrlTabHeld = false;
                e.Handled = true;
            }
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs args)
    {
        // Set up the notification pop up manager.
        var topLevel = TopLevel.GetTopLevel(this);
        _manager = new WindowNotificationManager(topLevel)
        {
            MaxItems = 3,
            Position = NotificationPosition.BottomRight
        };
    }

    private void Window_Closing(object? sender, Avalonia.Controls.WindowClosingEventArgs e)
    {
        if (_trayWindowService?.TryHandleClosing(this, e) == true)
        {
            return;
        }

        // Save our layout settings
        if (WindowState != WindowState.Minimized)
            ViewModel!.LayoutSettings.WindowLayout.Position = new Position(Position);
        ViewModel!.LayoutSettings.Save();
    }

    private void DoNotify(IInteractionContext<Notification, bool> interaction)
    {
        _manager?.Show(interaction.Input);
        interaction.SetOutput(true);
    }

    private void DoApplicationShutdown(IInteractionContext<bool, bool> interaction)
    {
        this.Close();
        interaction.SetOutput(true);
    }

    private void DoFocusPathBar(IInteractionContext<bool, bool> interaction)
    {
        PathBarTextBox.Focus();
        if (interaction.Input)
        {
            PathBarTextBox.SelectAll();
        }

        interaction.SetOutput(true);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        Focus();
    }
}
