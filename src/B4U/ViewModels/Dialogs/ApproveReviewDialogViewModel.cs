using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Collects an optional message before approving a Swarm review.
/// </summary>
public partial class ApproveReviewDialogViewModel : DialogViewModelBase
{
    [Reactive] private int _reviewId;
    [Reactive] private string _message = string.Empty;

    public ApproveReviewDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        int reviewId)
        : base(logger, notificationService)
    {
        ReviewId = reviewId;
    }
}
