using Avalonia.Input;
using B4U.ViewModels.Tools;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools;

public partial class BookmarkToolView : ReactiveUserControl<BookmarkToolViewModel>
{
    public BookmarkToolView()
    {
        InitializeComponent();
        BookmarkTreeDataGrid.DoubleTapped += OnTreeDataGridDoubleTapped;
    }

    private async void OnTreeDataGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel != null)
        {
            await ViewModel.OpenSelectedBookmark();
        }
    }
}
