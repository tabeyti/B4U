using Avalonia.Controls;
using Avalonia.Interactivity;
using B4U.Controls;
using B4U.Models.CodeReview;
using B4U.ViewModels.Tools.CodeReview;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools.CodeReview;

public partial class CodeReviewOverviewView : ReactiveUserControl<CodeReviewDocumentViewModel>
{
    public CodeReviewOverviewView()
    {
        InitializeComponent();
    }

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

    private void OnCommentThreadEditRequested(object? sender, CommentEventArgs e)
    {
        ViewModel?.ThreadsVm.BeginEditComment(e.Comment);
    }
}
