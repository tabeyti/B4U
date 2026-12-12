using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Interactivity;
using ReactiveUI.Avalonia;
using ReactiveUI;
using System;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.VisualTree;
using B4U.Behaviors;
using B4U.Configurations;
using B4U.ViewModels;
using B4U.Views.Tools;
using System.Reactive.Disposables;

namespace B4U.Views;

public partial class MainWindow : ReactiveWindow<MainWindowViewModel>
{
    private WindowNotificationManager? _manager;
    private bool _isCtrlTabHeld;

    public MainWindow()
    {
        InitializeComponent();

        // If design code is using this file, ignore ViewModel usage so that previewer works
        if (Design.IsDesignMode) return;

        this.WhenActivated(d =>
        {
            MainWindowViewModel viewModel = ViewModel!;
            // Register our window with the user message notify interaction do display the popup.
            d(viewModel.NotificationService.NotifyInteraction.RegisterHandler(DoNotify));
            // Register our view model's application shutdown interaction
            d(viewModel.ApplicationShutdownInteraction.RegisterHandler(DoApplicationShutdown));
            d(viewModel.PathBarViewModel.FocusPathBarInteraction.RegisterHandler(DoFocusPathBar));

            Action<ToolViewModelBase> restoreToolFocus = tool =>
                ToolActivationFocusBehavior.RequestFocus(DockControl, tool);
            viewModel.ToolPalette.ToolActivated += restoreToolFocus;
            viewModel.ToolSwitcher.ToolActivated += restoreToolFocus;
            d(Disposable.Create(() =>
            {
                viewModel.ToolPalette.ToolActivated -= restoreToolFocus;
                viewModel.ToolSwitcher.ToolActivated -= restoreToolFocus;
            }));
        });
        
        // Handle keyboard events in the tunnel phase so tool switcher hotkeys are
        // processed before focused controls consume arrows/tab.
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
    }
    
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel == null) return;
        
        var switcher = ViewModel.ToolSwitcher;
        var palette = ViewModel.ToolPalette;
        var goToSpec = ViewModel.GoToSpec;
        
        if (e.Key == Key.P && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            switcher.CancelCommand.Execute().Subscribe();
            goToSpec.CancelCommand.Execute().Subscribe();
            _isCtrlTabHeld = false;
            palette.Open();
            ToolPaletteOverlay.EnsureFocus();
            return;
        }

        if (e.Key == Key.G && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            switcher.CancelCommand.Execute().Subscribe();
            palette.CancelCommand.Execute().Subscribe();
            _isCtrlTabHeld = false;
            goToSpec.Open();
            GoToSpecOverlay.EnsureFocus();
            return;
        }

        // Ctrl+Tab to open/navigate tool switcher
        if (e.Key == Key.Tab && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            e.Handled = true;
            palette.CancelCommand.Execute().Subscribe();
            goToSpec.CancelCommand.Execute().Subscribe();
            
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
        else if (!switcher.IsOpen && !palette.IsOpen && !goToSpec.IsOpen && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            if (IsDiffDocumentKeyboardScope(e.Source))
            {
                return;
            }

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
        else if (palette.IsOpen)
        {
            if (e.Key == Key.Down)
            {
                palette.SelectNext();
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                palette.SelectPrevious();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                palette.ConfirmSelectionCommand.Execute().Subscribe();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                palette.CancelCommand.Execute().Subscribe();
                e.Handled = true;
            }
        }
        else if (goToSpec.IsOpen)
        {
            if (e.Key == Key.Down)
            {
                goToSpec.SelectNext();
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                goToSpec.SelectPrevious();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                goToSpec.ConfirmCommand.Execute().Subscribe();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                goToSpec.CancelCommand.Execute().Subscribe();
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

    private static bool IsDiffDocumentKeyboardScope(object? source)
    {
        return source is Visual visual
            && visual.FindAncestorOfType<DiffDocumentView>(includeSelf: true) != null;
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

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (Design.IsDesignMode || ViewModel is not { } viewModel)
        {
            return;
        }

        if (WindowState != WindowState.Minimized)
        {
            viewModel.LayoutSettings.WindowLayout.Position = new Position(Position);
        }

        viewModel.LayoutSettings.Save();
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
            PathBarTextBox.FindDescendantOfType<TextBox>()?.SelectAll();
        }

        interaction.SetOutput(true);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        RestoreSavedWindowPosition();
        Focus();
    }

    private void RestoreSavedWindowPosition()
    {
        if (ViewModel?.LayoutSettings.WindowLayout.Position is not { } savedPosition)
        {
            return;
        }

        // Don't force a position while maximized/fullscreen; let the platform place it.
        if (WindowState != WindowState.Normal)
        {
            return;
        }

        PixelPoint pixelPoint = savedPosition.GetPixelPoint();
        if (!IsPointOnAnyScreen(pixelPoint))
        {
            return;
        }

        Position = pixelPoint;
    }

    private bool IsPointOnAnyScreen(PixelPoint point)
    {
        Screens? screens = Screens;
        if (screens is null)
        {
            return true;
        }

        foreach (Screen screen in screens.All)
        {
            PixelRect area = screen.WorkingArea;
            if (point.X >= area.X
                && point.X < area.X + area.Width
                && point.Y >= area.Y
                && point.Y < area.Y + area.Height)
            {
                return true;
            }
        }

        return false;
    }
}
