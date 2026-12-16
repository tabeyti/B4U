using ReactiveUI.Avalonia;
using B4U.ViewModels.Dialogs;

namespace B4U.Views.Dialogs
{
    /// <summary>
    /// View for creating or editing a change group.
    /// </summary>
    public partial class ChangeGroupDialogView : ReactiveUserControl<ChangeGroupDialogViewModel>
    {
        public ChangeGroupDialogView()
        {
			InitializeComponent();
		}
    }
}
