using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Reactive.Linq;

namespace B4U.Views;

public partial class ToolSwitcherView : ReactiveUserControl<ToolSwitcherViewModel>
{
    public ToolSwitcherView()
    {
        InitializeComponent();

        this.WhenActivated(disposables =>
        {
            disposables(this.WhenAnyValue(x => x.ViewModel!.IsOpen)
                .Where(isOpen => isOpen)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => EnsureFocus()));
        });
    }

    public void EnsureFocus()
    {
        if (ViewModel == null)
        {
            return;
        }

        Focus();

        if (ViewModel.IsToolsPaneFocused)
        {
            ToolsListBox.Focus();
            return;
        }

        LayoutsListBox.Focus();
    }
}
