using Avalonia.Controls.Notifications;
using ReactiveUI;
using System;
using System.Threading.Tasks;

namespace B4U.Services.Base
{
    public interface INotificationService
    {
        public string Message { get; set; }

        public Interaction<Notification, bool> NotifyInteraction { get; }

        public Task NotifySuccess(string message, string? title = null);

        public Task NotifyInfo(string message, string? title = null);

        public Task NotifyWarning(string message, string? title = null);

        public Task NotifyError(string message, string? title = null);

        public Task NotifyError(Exception ex, string? message = null, string? title = null);
    }
}
