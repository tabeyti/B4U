using B4U.ViewModels.Embedded;
using ReactiveUI.Avalonia;

namespace B4U.Views.Embedded;

/// <summary>
/// Reusable connection manager content view.
/// </summary>
public partial class ConnectionManagerView : ReactiveUserControl<ConnectionManagerViewModel>
{
    public ConnectionManagerView()
    {
        InitializeComponent();
    }
}
