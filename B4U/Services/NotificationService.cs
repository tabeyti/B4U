using Avalonia.Controls.Notifications;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Models.Notifications;
using B4U.Services.Base;
using ReactiveUI;
using Serilog;
using System;
using System.Collections.Generic;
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
        private readonly UserSettings? _userSettings;
        private readonly INativeNotificationService? _nativeNotificationService;
        private readonly IWindowActivityService? _windowActivityService;
        private readonly ILogger _logger;
        private readonly Dictionary<string, DateTimeOffset> _failureThrottle = new(StringComparer.Ordinal);

        /// <summary>
        /// Our message buffer to both send a notification to the user as well
        /// as notify other logging endpoints.
        /// </summary>
        private string _message = string.Empty;
        public string Message
        {
            get => _message;
            // Setter intentionally logs every message before notifying subscribers.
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
            _logger = Log.Logger;
            this.NotifyInteraction = new();
        }

        public NotificationService(
            UserSettings userSettings,
            INativeNotificationService nativeNotificationService,
            IWindowActivityService windowActivityService,
            ILogger logger)
        {
            _userSettings = userSettings;
            _nativeNotificationService = nativeNotificationService;
            _windowActivityService = windowActivityService;
            _logger = logger;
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
            await NotifyAsync(new AppNotificationRequest
            {
                Title = title ?? "Success",
                Message = message,
                Severity = AppNotificationSeverity.Success
            });
        }

        /// <summary>
        /// Notifies the user of an info message.
        /// </summary>
        /// <param name="message">Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        public async Task NotifyInfo(string message, string? title = null)
        {
            await NotifyAsync(new AppNotificationRequest
            {
                Title = title ?? "Info",
                Message = message,
                Severity = AppNotificationSeverity.Info
            });
        }

        /// <summary>
        /// Notifies the user of a warning message.
        /// </summary>
        /// <param name="message">Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        public async Task NotifyWarning(string message, string? title = null)
        {
            await NotifyAsync(new AppNotificationRequest
            {
                Title = title ?? "Warning",
                Message = message,
                Severity = AppNotificationSeverity.Warning
            });
        }

        /// <summary>
        /// Notifies the user of an error message.
        /// </summary>
        /// <param name="message">Message to notify.</param>
        /// <param name="title">Optional notification title</param>
        public async Task NotifyError(string message, string? title = null)
        {
            await NotifyAsync(new AppNotificationRequest
            {
                Title = title ?? "Error",
                Message = message,
                Severity = AppNotificationSeverity.Error
            });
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
            _logger.Error(ex, message);
            await NotifyAsync(new AppNotificationRequest
            {
                Title = title ?? "Error",
                Message = message,
                Severity = AppNotificationSeverity.Error
            });
        }

        /// <inheritdoc />
        public async Task NotifyAsync(AppNotificationRequest request)
        {
            LogRequest(request);
            await NotifyInternal(
                request.Message,
                request.Title,
                MapNotificationType(request.Severity));

            if (ShouldRouteNative(request))
            {
                try
                {
                    await _nativeNotificationService!.InitializeAsync();
                    if (!_nativeNotificationService.IsAvailable)
                    {
                        return;
                    }

                    AppNotificationRequest nativeRequest = request with
                    {
                        ShowNativeActionButton = _userSettings!.NativeNotifications.ShowActionButtons
                    };
                    await _nativeNotificationService.ShowAsync(nativeRequest);
                }
                catch (Exception ex)
                {
                    _logger.Warning(ex, "Failed to show native notification: {Title}", request.Title);
                }
            }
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

        private void LogRequest(AppNotificationRequest request)
        {
            switch (request.Severity)
            {
                case AppNotificationSeverity.Warning:
                    _logger.Warning("{Title}: {Message}", request.Title, request.Message);
                    break;
                case AppNotificationSeverity.Error:
                    _logger.Error("{Title}: {Message}", request.Title, request.Message);
                    break;
                default:
                    _logger.Information("{Title}: {Message}", request.Title, request.Message);
                    break;
            }
        }

        private bool ShouldRouteNative(AppNotificationRequest request)
        {
            if (!request.AllowNativeNotification ||
                _userSettings?.NativeNotifications == null ||
                _nativeNotificationService == null ||
                _windowActivityService == null)
            {
                return false;
            }

            NativeNotificationSettings settings = _userSettings.NativeNotifications;
            if (!settings.IsEnabled)
            {
                return false;
            }

            if (!IsCategoryEnabled(request.Category, settings.Categories))
            {
                return false;
            }

            if (IsCompletionCategory(request.Category) &&
                request.OperationDuration.HasValue &&
                request.OperationDuration.Value.TotalSeconds < settings.MinimumOperationDurationSeconds)
            {
                return false;
            }

            if (request.Category == AppNotificationCategory.OperationFailed &&
                IsRepeatedFailureThrottled(request, settings.RepeatedFailureThrottleSeconds))
            {
                return false;
            }

            return settings.DeliveryMode switch
            {
                NativeNotificationDeliveryMode.Always => true,
                NativeNotificationDeliveryMode.WarningsAndErrorsOnly =>
                    request.Severity is AppNotificationSeverity.Warning or AppNotificationSeverity.Error ||
                    _windowActivityService.IsAppInactive,
                _ => _windowActivityService.IsAppInactive
            };
        }

        private bool IsRepeatedFailureThrottled(AppNotificationRequest request, int throttleSeconds)
        {
            if (throttleSeconds <= 0)
            {
                return false;
            }

            string fingerprint = $"{request.Category}|{request.Title}|{request.Message}";
            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (_failureThrottle.TryGetValue(fingerprint, out DateTimeOffset last) &&
                now - last < TimeSpan.FromSeconds(throttleSeconds))
            {
                return true;
            }

            _failureThrottle[fingerprint] = now;
            return false;
        }

        private static bool IsCategoryEnabled(
            AppNotificationCategory category,
            NativeNotificationCategorySettings categories) =>
            category switch
            {
                AppNotificationCategory.General => true,
                AppNotificationCategory.SyncCompleted => categories.SyncCompleted,
                AppNotificationCategory.LongRunningOperationCompleted => categories.LongRunningOperationCompleted,
                AppNotificationCategory.OperationFailed => categories.OperationFailed,
                AppNotificationCategory.AuthenticationRequired => categories.AuthenticationRequired,
                AppNotificationCategory.ConnectionStatus => categories.ConnectionStatus,
                AppNotificationCategory.ReviewUpdate => categories.ReviewUpdates,
                _ => false
            };

        private static bool IsCompletionCategory(AppNotificationCategory category) =>
            category is AppNotificationCategory.SyncCompleted or AppNotificationCategory.LongRunningOperationCompleted;

        private static NotificationType MapNotificationType(AppNotificationSeverity severity) =>
            severity switch
            {
                AppNotificationSeverity.Success => NotificationType.Success,
                AppNotificationSeverity.Warning => NotificationType.Warning,
                AppNotificationSeverity.Error => NotificationType.Error,
                _ => NotificationType.Information
            };
    }
}
