using Avalonia.Input;
using Avalonia.Interactivity;
using B4U.ViewModels.Tools.MergeCopy;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools.MergeCopy;

public partial class BranchDiffDocumentView : ReactiveUserControl<BranchDiffDocumentViewModel>
{
    public BranchDiffDocumentView()
    {
        InitializeComponent();
    }

    private void OnFileDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is BranchDiffDocumentViewModel vm)
        {
            _ = vm.OpenSelectedFileDiffAsync();
        }
    }
}
