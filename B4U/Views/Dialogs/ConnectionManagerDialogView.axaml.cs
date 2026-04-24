using B4U.ViewModels.Dialogs;
using ReactiveUI.Avalonia;

namespace B4U.Views.Dialogs;

/// <summary>
/// View for managing Perforce connections.
/// </summary>
public partial class ConnectionManagerDialogView : ReactiveUserControl<ConnectionManagerDialogViewModel>
{
    public ConnectionManagerDialogView()
    {
        InitializeComponent();
    }
}
