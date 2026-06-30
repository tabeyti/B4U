using Irihi.Avalonia.Shared.Contracts;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Reactive;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs.Base
{
    /// <summary>
    /// Base class for all dialog view models in B4U.
    /// Provides common dialog functionality including OK/Cancel commands and result handling.
    /// </summary>
    public abstract partial class DialogViewModelBase : ViewModelBase, IDialogContext
    {
        protected readonly ILogger _logger;
        protected readonly INotificationService _notificationService;
        public event EventHandler<object?>? RequestClose;
        public void Close() => RequestClose?.Invoke(this, DialogResult);

        /// <summary>
        /// The result of the dialog operation. Null = no result, true = confirmed/OK, false = cancelled.
        /// </summary>
        [Reactive] private bool? _dialogResult;

        /// <summary>
        /// Indicates if the dialog is currently performing an operation.
        /// </summary>
        [Reactive] private bool _isWorking = false;

        /// <summary>
        /// Command to confirm/OK the dialog.
        /// </summary>
        public ReactiveCommand<Unit, Unit> OKCommand { get; }

        /// <summary>
        /// Command to cancel the dialog.
        /// </summary>
        public ReactiveCommand<Unit, Unit> CancelCommand { get; }

        protected DialogViewModelBase(ILogger logger, INotificationService notificationService)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));

            // Source-generator commands cannot express this shared base-class async canExecute pattern cleanly.
            var canExecute = this.WhenAnyValue(x => x.IsWorking, working => !working);
            
            OKCommand = ReactiveCommand.CreateFromTask(async () => { await OnOKAsync(); }, canExecute);
            CancelCommand = ReactiveCommand.CreateFromTask(async () => { await OnCancelAsync(); }, canExecute);
        }

        /// <summary>
        /// Override this method to perform custom validation or processing before confirming the dialog.
        /// </summary>
        /// <returns>True to close dialog with positive result, false to keep dialog open</returns>
        protected virtual async Task<bool> OnOKAsync()
        {
            try
            {
                IsWorking = true;
                
                if (await ValidateAsync())
                {
                    DialogResult = true;
                    RequestClose?.Invoke(this, true);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error during dialog OK operation");
                await _notificationService.NotifyError(ex, "Dialog operation failed");
                return false;
            }
            finally
            {
                IsWorking = false;
            }
        }

        /// <summary>
        /// Override this method to perform custom cleanup or validation before cancelling the dialog.
        /// </summary>
        /// <returns>True to close dialog with negative result, false to keep dialog open</returns>
        protected virtual async Task<bool> OnCancelAsync()
        {
            try
            {
                IsWorking = true;
                
                if (await CanCancelAsync())
                {
                    DialogResult = false;
                    RequestClose?.Invoke(this, false);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error during dialog cancel operation");
                await _notificationService.NotifyError(ex, "Dialog cancellation failed");
                return false;
            }
            finally
            {
                IsWorking = false;
            }
        }

        /// <summary>
        /// Override this method to provide custom validation logic before confirming the dialog.
        /// </summary>
        /// <returns>True if validation passes, false otherwise</returns>
        protected virtual Task<bool> ValidateAsync()
        {
            return Task.FromResult(true);
        }

        /// <summary>
        /// Override this method to provide custom logic for whether the dialog can be cancelled.
        /// </summary>
        /// <returns>True if cancellation is allowed, false otherwise</returns>
        protected virtual Task<bool> CanCancelAsync()
        {
            return Task.FromResult(true);
        }
    }
}
