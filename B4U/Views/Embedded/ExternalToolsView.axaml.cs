using B4U.ViewModels.Embedded;
using ReactiveUI.Avalonia;

namespace B4U.Views.Embedded;

/// <summary>
/// Reusable external tools content view.
/// </summary>
public partial class ExternalToolsView : ReactiveUserControl<ExternalToolsViewModel>
{
    public ExternalToolsView()
    {
        InitializeComponent();
    }
}
