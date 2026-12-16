using B4U.ViewModels.Embedded;
using ReactiveUI.Avalonia;

namespace B4U.Views.Embedded;

/// <summary>
/// Reusable workspace editor content view.
/// </summary>
public partial class WorkspaceEditorView : ReactiveUserControl<WorkspaceEditorViewModel>
{
    public WorkspaceEditorView()
    {
        InitializeComponent();
    }
}
