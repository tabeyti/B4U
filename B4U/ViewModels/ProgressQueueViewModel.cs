using ReactiveUI;
using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using ReactiveUI.SourceGenerators;
using DynamicData.Binding;
using System.Windows.Input;

namespace B4U.ViewModels;

public partial class ProgressQueueViewModel : ViewModelBase
{
    private readonly SemaphoreSlim _lock = new(1);
    private readonly ObservableCollection<ProgressViewModel> _queuedItems = [];

    /// <summary>
    ///     Flag indicating there is overall progress activity occurring.
    /// </summary>
    [Reactive] private bool _active;

    /// <summary>
    ///     The active progress view model.
    /// </summary>
    [Reactive] private ProgressViewModel? _activeProgress;

    /// <summary>
    ///     Flag indicating whether our queue is empty.
    /// </summary>
    [Reactive] private bool _isQueueEmpty = true;

    public ProgressQueueViewModel()
    {
        // Subscribe to collection events to set the IsQueueEmpty if our queue/list becomes empty
        _queuedItems.ToObservableChangeSet(pq => pq)
            .Subscribe(pq =>
            {
                IsQueueEmpty = _queuedItems.Count == 0;
                RaiseQueueProjectionChanged();
            });

        QueuedItems = new ReadOnlyObservableCollection<ProgressViewModel>(_queuedItems);

        this.WhenAnyValue(vm => vm.ActiveProgress).Subscribe(_ => RaiseQueueProjectionChanged());
    }

    /// <summary>
    ///     The read-only list of queued progress view models.
    /// </summary>
    public ReadOnlyObservableCollection<ProgressViewModel> QueuedItems { get; }

    /// <summary>
    ///     Flag indicating whether there is an active progress item.
    /// </summary>
    public bool HasActiveProgress => ActiveProgress is not null;

    /// <summary>
    ///     Flag indicating whether there are queued items waiting behind the active operation.
    /// </summary>
    public bool HasQueuedItems => _queuedItems.Count > 0;

    /// <summary>
    ///     Flag indicating whether the progress details surface has something meaningful to show.
    /// </summary>
    public bool CanShowDetails => HasActiveProgress || HasQueuedItems;

    /// <summary>
    ///     Command used by summary surfaces to cancel the active progress item.
    /// </summary>
    public ICommand? ActiveCancelCommand => ActiveProgress?.CancelProgressCommand;

    public event EventHandler? QueueEmptied;

    /// <summary>
    ///     Enqueues an action that provides a progress view model instance.
    /// </summary>
    /// <param name="viewModel">The view model associated with this progress instance.</param>
    /// <param name="action">Async action which takes in a progress view model instance.</param>
    public async void EnqueueProgressItem<T>(
        T viewModel,
        Func<T, ProgressViewModel, Task> action,
        string title,
        string? details = null)
    {
        var progressViewModel = new ProgressViewModel
        {
            Title = title,
            Details = details ?? string.Empty
        };
        _queuedItems.Add(progressViewModel);

        // Subscribe to view model's cancellation flag to remove from queue on cancel
        progressViewModel.WhenAnyValue(pvm => pvm.IsCancelled).Subscribe(isCancelled =>
        {
            if (isCancelled)
            {
                _queuedItems.Remove(progressViewModel);
            }
        });

        await _lock.WaitAsync();

        try
        {
            // If queued item was cancelled, ignore action
            if (!_queuedItems.Contains(progressViewModel)) return;

            // Set the active progress instance and remove it from the queue
            Active = true;
            ActiveProgress = progressViewModel;
            _queuedItems.Remove(progressViewModel);

            await action(viewModel, progressViewModel);
        }
        finally
        {
            // Reset active progress and set overall queue activity based on number of items in queue
            ActiveProgress = default;
            Active = _queuedItems.Count > 0;
            // If our queue is empty, we can close the progress queue view
            if (_queuedItems.Count == 0)
            {
                IsQueueEmpty = true;
                try
                {
                    QueueEmptied?.Invoke(this, EventArgs.Empty);
                }
                catch
                {
                    // Guard to prevent attempting to close the dialog after it has already been dismissed.
                    // DialogHost throws an InvalidOperationException if RequestClose is invoked after the session ends,
                    // which can happen if the user manually closes the dialog (e.g. click-away) before async
                    // work completes.
                }
            }
            _lock.Release();
        }
    }

    private void RaiseQueueProjectionChanged()
    {
        this.RaisePropertyChanged(nameof(HasActiveProgress));
        this.RaisePropertyChanged(nameof(HasQueuedItems));
        this.RaisePropertyChanged(nameof(CanShowDetails));
        this.RaisePropertyChanged(nameof(ActiveCancelCommand));
    }
}
