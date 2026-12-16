using B4U.ViewModels.Embedded;
using ReactiveUI.Avalonia;

namespace B4U.Views.Embedded;

/// <summary>
/// Reusable workspace details content view.
/// </summary>
public partial class WorkspaceDetailsView : ReactiveUserControl<WorkspaceDetailsViewModel>
{
    public WorkspaceDetailsView()
    {
        InitializeComponent();
    }
}
