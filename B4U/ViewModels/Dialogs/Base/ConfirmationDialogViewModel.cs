using B4U.Services.Base;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs.Base
{
    /// <summary>
    /// Base view model for simple confirmation dialogs.
    /// </summary>
    public partial class ConfirmationDialogViewModel : DialogViewModelBase
    {
        /// <summary>
        /// The dialog title.
        /// </summary>
        [Reactive] private string _title = "Confirm";

        /// <summary>
        /// The confirmation message to display.
        /// </summary>
        [Reactive] private string _message = string.Empty;

        /// <summary>
        /// Optional detailed description or additional information.
        /// </summary>
        [Reactive] private string? _details;

        /// <summary>
        /// Text for the confirm button (defaults to "Yes").
        /// </summary>
        [Reactive] private string _confirmButtonText = "Yes";

        /// <summary>
        /// Text for the cancel button (defaults to "No").
        /// </summary>
        [Reactive] private string _cancelButtonText = "No";

        public ConfirmationDialogViewModel(ILogger logger, INotificationService notificationService) 
            : base(logger, notificationService)
        {
        }

        public ConfirmationDialogViewModel(string message, string title, ILogger logger, INotificationService notificationService)
            : this(logger, notificationService)
        {
            Message = message;
            Title = title;
        }
    }
}
