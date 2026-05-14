using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ReactiveUI.Avalonia;
using B4U.Controls;
using B4U.Models.CodeReview;
using B4U.ViewModels.Tools.CodeReview;

namespace B4U.Views.Tools.CodeReview;

public partial class CodeReviewDocumentView : ReactiveUserControl<CodeReviewDocumentViewModel>
{
    public CodeReviewDocumentView()
    {
        InitializeComponent();
    }

    private async void OnFileThreadClicked(object? sender, PointerPressedEventArgs e)
    {
        // Don't navigate when clicking interactive children (reaction buttons, reply, etc.)
        if (e.Source is Control source && source.GetVisualAncestors().OfType<Button>().Any())
            return;

        if (sender is CommentThreadControl { Tag: CodeReviewThread thread } && ViewModel?.ThreadsVm != null)
        {
            await ViewModel.ThreadsVm.NavigateToCommentLineAsync(thread);
        }
    }

    /// <summary>
    /// Handles reaction badge toggle from a <see cref="CommentThreadControl"/>.
    /// </summary>
    private async void OnCommentThreadReactionToggled(object? sender, ReactionEventArgs e)
    {
        if (ViewModel?.ThreadsVm == null) return;
        await ViewModel.ThreadsVm.ToggleReactionAsync(
            e.Comment,
            e.Emoji,
            e.HasCurrentUserReaction ? true : null);
    }

    /// <summary>
    /// Handles reaction picker selection from a <see cref="CommentThreadControl"/>.
    /// </summary>
    private async void OnCommentThreadReactionPicked(object? sender, ReactionEventArgs e)
    {
        if (ViewModel?.ThreadsVm == null) return;
        await ViewModel.ThreadsVm.ToggleReactionAsync(e.Comment, e.Emoji);
    }

    private void OnCommentThreadEditRequested(object? sender, CommentEventArgs e)
    {
        ViewModel?.ThreadsVm.BeginEditComment(e.Comment);
    }

    private async void OnCommentThreadDeleteRequested(object? sender, CommentEventArgs e)
    {
        if (ViewModel?.ThreadsVm == null) return;
        await ViewModel.ThreadsVm.DeleteCommentAsync(e.Comment.CommentId);
    }

    // ──────────────────────────────────────────────────────────────
    // Task action handlers (Overview task list)
    // ──────────────────────────────────────────────────────────────

    private async void OnTaskAddressClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: TaskItem task } && ViewModel?.ThreadsVm != null)
        {
            await ViewModel.ThreadsVm.SetTaskStateAsync(task.Comment.CommentId, CommentTaskState.Addressed);
            e.Handled = true;
        }
    }

    private async void OnTaskVerifyClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: TaskItem task } && ViewModel?.ThreadsVm != null)
        {
            await ViewModel.ThreadsVm.SetTaskStateAsync(task.Comment.CommentId, CommentTaskState.Verified);
            e.Handled = true;
        }
    }

    private async void OnTaskReopenClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: TaskItem task } && ViewModel?.ThreadsVm != null)
        {
            await ViewModel.ThreadsVm.SetTaskStateAsync(task.Comment.CommentId, CommentTaskState.Open);
            e.Handled = true;
        }
    }
}
