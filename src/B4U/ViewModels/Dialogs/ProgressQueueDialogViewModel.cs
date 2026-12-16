using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;

namespace B4U.ViewModels.Dialogs;

public partial class ProgressQueueDialogViewModel : DialogViewModelBase
{
    private readonly ProgressQueueViewModel _progressQueueViewModel;

    [Reactive] private string _emptyStateMessage = "No progress is currently active.";

    public ProgressQueueDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        ProgressQueueViewModel progressQueueViewModel)
        : base(logger, notificationService)
    {
        _progressQueueViewModel = progressQueueViewModel ?? throw new ArgumentNullException(nameof(progressQueueViewModel));
    }

    public ProgressQueueViewModel ProgressQueue => _progressQueueViewModel;
}
