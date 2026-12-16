using Avalonia.Controls;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Reactive.Linq;

namespace B4U.Views;

public partial class ToolPaletteView : ReactiveUserControl<ToolPaletteViewModel>
{
    public ToolPaletteView()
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
        SearchBox.Focus();
        SearchBox.SelectAll();
    }
}
