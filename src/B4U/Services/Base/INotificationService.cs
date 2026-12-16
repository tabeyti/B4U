using Avalonia.Controls.Notifications;
using B4U.Models.Notifications;
using ReactiveUI;
using System;
using System.Threading.Tasks;

namespace B4U.Services.Base
{
    public interface INotificationService
    {
        public string Message { get; set; }

        public Interaction<Notification, bool> NotifyInteraction { get; }

        /// <summary>
        /// Sends a typed notification request through configured app notification surfaces.
        /// </summary>
        public Task NotifyAsync(AppNotificationRequest request) => Task.CompletedTask;

        public Task NotifySuccess(string message, string? title = null);

        public Task NotifyInfo(string message, string? title = null);

        public Task NotifyWarning(string message, string? title = null);

        public Task NotifyError(string message, string? title = null);

        public Task NotifyError(Exception ex, string? message = null, string? title = null);
    }
}
