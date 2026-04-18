using Avalonia.Controls.Notifications;
using Avalonia.Threading;
using B4U.Services.Base;
using ReactiveUI;
using Serilog;
using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace B4U.Services
{
    /// <summary>
    /// Service/model for notifying a user of various message types such as
    /// success, warning, etc. Uses the avalonia notification class so that
    /// either the window or host os hooks can both utilize this service for
    /// displaying the notification.
    /// </summary>
    public class NotificationService : ReactiveObject, INotificationService
    {
        /// <summary>
        /// Our message buffer to both send a notification to the user as well
        /// as notify other logging endpoints.
        /// </summary>
        private string _message = string.Empty;
        public string Message
        {
            get => _message;
            set
            {
                Log.Logger.Information(value);
                this.RaiseAndSetIfChanged(ref _message, value);
            }
        }

        public Interaction<Notification, bool> NotifyInteraction { get; }

        private readonly TimeSpan _defaultExpiry = TimeSpan.FromSeconds(8);

        public NotificationService()
        {
            this.NotifyInteraction = new();
        }

        /// <summary>
        /// Notifies the user of a success message.
        /// </summary>
        /// <param name="message">Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        /// <returns></returns>
        public async Task NotifySuccess(string message, string? title = null)
        {
            await NotifyInternal(message, title ?? "Success", NotificationType.Success);
            Log.Logger.Information(message);
        }

        /// <summary>
        /// Notifies the user of an info message.
        /// </summary>
        /// <param name="message">Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        public async Task NotifyInfo(string message, string? title = null)
        {
            await NotifyInternal(message, title ?? "Info", NotificationType.Information);
            Log.Logger.Information(message);
        }

        /// <summary>
        /// Notifies the user of a warning message.
        /// </summary>
        /// <param name="message">Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        public async Task NotifyWarning(string message, string? title = null)
        {
            await NotifyInternal(message, title ?? "Warning", NotificationType.Warning);
            Log.Logger.Warning(message);
        }

        /// <summary>
        /// Notifies the user of an error message.
        /// </summary>
        /// <param name="message">Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        public async Task NotifyError(string message, string? title = null)
        {
            await NotifyInternal(message, title ?? "Error", NotificationType.Error);
            Log.Logger.Error(message);
        }

        /// <summary>
        /// Notifies the user of an exception.
        /// </summary>
        /// <param name="ex">The exception to notify on.</param>
        /// <param name="message">Optional Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        public async Task NotifyError(Exception ex, string? message = null, string? title = null)
        {
            message = message ?? ex.Message;
            await NotifyInternal(message, title ?? "Error", NotificationType.Error);
            Log.Logger.Error(ex, message);
        }

        private async Task NotifyInternal(string message, string title, NotificationType type, TimeSpan? expiration = null)
        {
            expiration ??= _defaultExpiry;
            var notification = new Notification(title, message, type, expiration);

            // Ensure notification is shown on UI thread
            if (Dispatcher.UIThread.CheckAccess())
            {
                await this.NotifyInteraction.Handle(notification);
            }
            else
            {
                await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    await this.NotifyInteraction.Handle(notification);
                });
            }
        }
    }
}
