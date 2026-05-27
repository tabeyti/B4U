using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using B4U.Controls;
using B4U.Models.CodeReview;
using B4U.ViewModels.Tools.CodeReview;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools.CodeReview;

public partial class CodeReviewFilesChangedView : ReactiveUserControl<CodeReviewDocumentViewModel>
{
    private const double MinDrawerHeight = 180;
    private const double MaxDrawerHeight = 620;

    private bool _isResizingDrawer;
    private double _resizeStartY;
    private double _resizeStartHeight;

    public CodeReviewFilesChangedView()
    {
        InitializeComponent();
    }

    private async void OnFileThreadClicked(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Control source && source.GetVisualAncestors().OfType<Button>().Any())
            return;

        if (sender is CommentThreadControl { Tag: CodeReviewThread thread } && ViewModel?.ThreadsVm != null)
        {
            await ViewModel.ThreadsVm.NavigateToCommentLineAsync(thread);
        }
    }

    private async void OnCommentThreadReactionToggled(object? sender, ReactionEventArgs e)
    {
        if (ViewModel?.ThreadsVm == null) return;
        await ViewModel.ThreadsVm.ToggleReactionAsync(
            e.Comment,
            e.Emoji,
            e.HasCurrentUserReaction ? true : null);
    }

    private async void OnCommentThreadReactionPicked(object? sender, ReactionEventArgs e)
    {
        if (ViewModel?.ThreadsVm == null) return;
        await ViewModel.ThreadsVm.ToggleReactionAsync(e.Comment, e.Emoji);
    }

    private void OnCommentThreadEditRequested(object? sender, CommentEventArgs e)
    {
        ViewModel?.ThreadsVm.BeginEditComment(e.Comment);
    }

    private void OnDrawerResizeHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not InputElement inputElement || FileCommentsDrawer is null)
        {
            return;
        }

        _isResizingDrawer = true;
        _resizeStartY = e.GetPosition(this).Y;
        _resizeStartHeight = FileCommentsDrawer.Height;
        e.Pointer.Capture(inputElement);
        e.Handled = true;
    }

    private void OnDrawerResizeHandleMoved(object? sender, PointerEventArgs e)
    {
        if (!_isResizingDrawer || FileCommentsDrawer is null)
        {
            return;
        }

        double currentY = e.GetPosition(this).Y;
        double deltaY = _resizeStartY - currentY;
        double targetHeight = _resizeStartHeight + deltaY;
        FileCommentsDrawer.Height = double.Clamp(targetHeight, MinDrawerHeight, MaxDrawerHeight);
        e.Handled = true;
    }

    private void OnDrawerResizeHandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is InputElement)
        {
            e.Pointer.Capture(null);
        }

        _isResizingDrawer = false;
        e.Handled = true;
    }
}
