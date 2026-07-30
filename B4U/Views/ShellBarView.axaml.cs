using Avalonia.Controls;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Reactive.Linq;

namespace B4U.Views;

public partial class ShellBarView : ReactiveUserControl<ShellBarSurfaceViewModel>
{
    public ShellBarView()
    {
        InitializeComponent();

        this.WhenActivated(disposables =>
        {
            if (ViewModel is null)
            {
                return;
            }

            disposables(this.WhenAnyValue(x => x.ViewModel!.IsCompactMode)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(new Action<bool>(isCompact => PseudoClasses.Set(":compact", isCompact))));
        });
    }
}
