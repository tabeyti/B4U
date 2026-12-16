using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Configuration;
using B4U.Models.Notifications;
using B4U.Services;
using B4U.Services.Base;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

public sealed class NotificationServiceTests
{
    [AvaloniaFact]
    public async Task NotifyAsync_RoutesNative_WhenEnabledCategoryAndInactive()
    {
        var settings = CreateSettings();
        var native = new RecordingNativeNotificationService(true);
        var windowActivity = new StubWindowActivityService(true);
        var service = CreateService(settings, native, windowActivity);

        using IDisposable handler = service.NotifyInteraction.RegisterHandler(context => context.SetOutput(true));

        await service.NotifyAsync(new AppNotificationRequest
        {
            Title = "Sync complete",
            Message = "10 files updated.",
            Severity = AppNotificationSeverity.Success,
            Category = AppNotificationCategory.SyncCompleted,
            AllowNativeNotification = true,
            OperationDuration = TimeSpan.FromSeconds(12)
        });

        Assert.Single(native.Requests);
    }

    [AvaloniaFact]
    public async Task NotifyAsync_DoesNotRouteNative_ForLegacyWrapper()
    {
        var settings = CreateSettings();
        var native = new RecordingNativeNotificationService(true);
        var windowActivity = new StubWindowActivityService(true);
        var service = CreateService(settings, native, windowActivity);

        using IDisposable handler = service.NotifyInteraction.RegisterHandler(context => context.SetOutput(true));

        await service.NotifySuccess("Saved");

        Assert.Empty(native.Requests);
    }

    [AvaloniaFact]
    public async Task NotifyAsync_SuppressesCompletionBelowMinimumDuration()
    {
        var settings = CreateSettings();
        var native = new RecordingNativeNotificationService(true);
        var windowActivity = new StubWindowActivityService(true);
        var service = CreateService(settings, native, windowActivity);

        using IDisposable handler = service.NotifyInteraction.RegisterHandler(context => context.SetOutput(true));

        await service.NotifyAsync(new AppNotificationRequest
        {
            Title = "Sync complete",
            Message = "1 file updated.",
            Severity = AppNotificationSeverity.Success,
            Category = AppNotificationCategory.SyncCompleted,
            AllowNativeNotification = true,
            OperationDuration = TimeSpan.FromSeconds(2)
        });

        Assert.Empty(native.Requests);
    }

    [AvaloniaFact]
    public async Task NotifyAsync_ThrottlesRepeatedFailures()
    {
        var settings = CreateSettings();
        var native = new RecordingNativeNotificationService(true);
        var windowActivity = new StubWindowActivityService(true);
        var service = CreateService(settings, native, windowActivity);

        using IDisposable handler = service.NotifyInteraction.RegisterHandler(context => context.SetOutput(true));
        var request = new AppNotificationRequest
        {
            Title = "Operation failed",
            Message = "Server unavailable.",
            Severity = AppNotificationSeverity.Error,
            Category = AppNotificationCategory.OperationFailed,
            AllowNativeNotification = true
        };

        await service.NotifyAsync(request);
        await service.NotifyAsync(request);

        Assert.Single(native.Requests);
    }

    private static UserSettings CreateSettings()
    {
        var settings = new UserSettings(string.Empty)
        {
            NativeNotifications = new NativeNotificationSettings
            {
                IsEnabled = true,
                DeliveryMode = NativeNotificationDeliveryMode.WhenAppInactive,
                MinimumOperationDurationSeconds = 10,
                RepeatedFailureThrottleSeconds = 60
            }
        };
        return settings;
    }

    private static NotificationService CreateService(
        UserSettings settings,
        INativeNotificationService native,
        IWindowActivityService windowActivity) =>
        new(settings, native, windowActivity, new LoggerConfiguration().CreateLogger());

    private sealed class RecordingNativeNotificationService : INativeNotificationService
    {
        public RecordingNativeNotificationService(bool isAvailable)
        {
            IsAvailable = isAvailable;
        }

        public bool IsAvailable { get; }
        public string PlatformName => "Test";
        public string AvailabilityStatus => "Test native notifications are available.";
        public List<AppNotificationRequest> Requests { get; } = [];
        public Task InitializeAsync() => Task.CompletedTask;

        public Task ShowAsync(AppNotificationRequest request)
        {
            Requests.Add(request);
            return Task.CompletedTask;
        }

        public void Dispose()
        {
        }
    }

    private sealed class StubWindowActivityService : IWindowActivityService
    {
        public StubWindowActivityService(bool isAppInactive)
        {
            IsAppInactive = isAppInactive;
        }

        public bool IsMainWindowVisible => !IsAppInactive;
        public bool IsMainWindowActive => !IsAppInactive;
        public bool IsAppInactive { get; }
    }
}
