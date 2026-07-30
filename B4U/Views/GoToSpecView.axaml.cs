using System;
using System.Reactive.Linq;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace B4U.Views;

public partial class GoToSpecView : ReactiveUserControl<GoToSpecViewModel>
{
    public GoToSpecView()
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
        SpecBox.Focus();
        SpecBox.SelectAll();
    }
}
