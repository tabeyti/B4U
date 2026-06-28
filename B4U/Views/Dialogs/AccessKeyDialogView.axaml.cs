using B4U.ViewModels.Dialogs;
using ReactiveUI.Avalonia;

namespace B4U.Views.Dialogs;

/// <summary>
/// View for entering a signed B4U access key.
/// </summary>
public partial class AccessKeyDialogView : ReactiveUserControl<AccessKeyDialogViewModel>
{
    public AccessKeyDialogView()
    {
        InitializeComponent();
    }
}
