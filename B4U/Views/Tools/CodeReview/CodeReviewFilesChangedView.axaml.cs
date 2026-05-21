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
}
