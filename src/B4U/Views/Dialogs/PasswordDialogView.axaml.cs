using ReactiveUI.Avalonia;
using B4U.ViewModels.Dialogs;

namespace B4U.Views.Dialogs
{
    /// <summary>
    /// View for password authentication dialog.
    /// </summary>
    public partial class PasswordDialogView : ReactiveUserControl<PasswordDialogViewModel>
    {
        public PasswordDialogView()
        {
            InitializeComponent();
        }
    }
}
