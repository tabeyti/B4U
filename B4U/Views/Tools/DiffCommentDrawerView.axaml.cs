using Avalonia.Controls;
using B4U.Controls;
using B4U.ViewModels.Tools.CodeReview;

namespace B4U.Views.Tools;

public partial class DiffCommentDrawerView : UserControl
{
    public DiffCommentDrawerView()
    {
        InitializeComponent();
    }

    private async void OnCommentThreadReactionToggled(object? sender, ReactionEventArgs e)
    {
        if (DataContext is not DiffCommentOverlayViewModel vm) return;
        await vm.ToggleReactionAsync(e.Comment, e.Emoji, e.HasCurrentUserReaction ? true : null);
    }

    private async void OnCommentThreadReactionPicked(object? sender, ReactionEventArgs e)
    {
        if (DataContext is not DiffCommentOverlayViewModel vm) return;
        await vm.ToggleReactionAsync(e.Comment, e.Emoji);
    }

    private void OnCommentThreadEditRequested(object? sender, CommentEventArgs e)
    {
        if (DataContext is not DiffCommentOverlayViewModel vm) return;
        vm.BeginEditComment(e.Comment);
    }
}
