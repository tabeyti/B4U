using Avalonia.Controls;
using B4U.ViewModels.Dialogs;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace B4U.Views.Dialogs;

public partial class SettingsDialogView : ReactiveUserControl<SettingsDialogViewModel>
{
    public SettingsDialogView()
    {
        InitializeComponent();
    }
}
