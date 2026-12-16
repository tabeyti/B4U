using Avalonia.Controls;
using Avalonia;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Reactive.Linq;

namespace B4U.Views;

public partial class HeaderStatusView : ReactiveUserControl<HeaderStatusViewModel>
{
    public static readonly StyledProperty<object?> HeaderContentProperty =
        AvaloniaProperty.Register<HeaderStatusView, object?>(nameof(HeaderContent));

    public HeaderStatusView()
    {
        InitializeComponent();
        
        this.WhenActivated(d =>
        {
            if (ViewModel is null) return;
            
            d(this.WhenAnyValue(x => x.ViewModel!.IsCompactMode)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(new Action<bool>(isCompact => PseudoClasses.Set(":compact", isCompact))));
        });
    }

    public object? HeaderContent
    {
        get => GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }
}
