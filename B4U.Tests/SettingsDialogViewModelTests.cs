using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using B4U.Configuration;
using B4U.Models.Notifications;
using B4U.Models.ContextMenus;
using B4U.Perforce;
using B4U.Services.Base;
using B4U.Services.ContextMenus;
using B4U.ViewModels.Dialogs;
using ReactiveUI;
using Serilog;
using Xunit;

namespace B4U.Tests;

public sealed class SettingsDialogViewModelTests
{
    private static readonly MethodInfo OnOkAsyncMethod =
        typeof(SettingsDialogViewModel).GetMethod("OnOKAsync", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("SettingsDialogViewModel.OnOKAsync not found.");

    [Fact]
    public async Task SavingSettings_PersistsAndAppliesNativeLogging()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"b4u-settings-{Guid.NewGuid():N}.json");

        try
        {
            var userSettings = new UserSettings(tempFile);
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger());
            var viewModel = new SettingsDialogViewModel(
                userSettings,
                new StubAutoRefreshService(),
                perforceService,
                new EmptyContextMenuRegistry(),
                new ContextMenuSettingsService(userSettings),
                null,
                new StubNotificationService(),
                new LoggerConfiguration().CreateLogger());

            viewModel.NativeLoggingEnabled = true;
            viewModel.IncludeRawNativePayloads = true;

            bool result = await InvokeOnOkAsync(viewModel);

            Assert.True(result);
            Assert.True(userSettings.NativeLogging.IsEnabled);
            Assert.True(userSettings.NativeLogging.IncludeRawPayloads);
            Assert.True(perforceService.NativeLoggingOptions.Enabled);
            Assert.True(perforceService.NativeLoggingOptions.IncludeRawPayloads);

            string json = File.ReadAllText(tempFile);
            Assert.Contains("\"NativeLogging\"", json, StringComparison.Ordinal);
            Assert.Contains("\"IsEnabled\": true", json, StringComparison.Ordinal);
            Assert.Contains("\"IncludeRawPayloads\": true", json, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public async Task SavingSettings_PersistsNativeNotificationSettings()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"b4u-settings-{Guid.NewGuid():N}.json");

        try
        {
            var userSettings = new UserSettings(tempFile);
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger());
            var viewModel = new SettingsDialogViewModel(
                userSettings,
                new StubAutoRefreshService(),
                perforceService,
                new EmptyContextMenuRegistry(),
                new ContextMenuSettingsService(userSettings),
                null,
                new StubNotificationService(),
                new LoggerConfiguration().CreateLogger());

            viewModel.NativeNotificationsEnabled = true;
            viewModel.SelectedNativeNotificationDeliveryMode = NativeNotificationDeliveryMode.Always;
            viewModel.MinimumOperationDurationSeconds = 15;
            viewModel.RepeatedFailureThrottleSeconds = 90;
            viewModel.NativeNotificationShowActionButtons = false;
            viewModel.NotifyConnectionStatus = true;
            viewModel.NotifyReviewUpdates = true;

            bool result = await InvokeOnOkAsync(viewModel);

            Assert.True(result);
            Assert.True(userSettings.NativeNotifications.IsEnabled);
            Assert.Equal(NativeNotificationDeliveryMode.Always, userSettings.NativeNotifications.DeliveryMode);
            Assert.Equal(15, userSettings.NativeNotifications.MinimumOperationDurationSeconds);
            Assert.Equal(90, userSettings.NativeNotifications.RepeatedFailureThrottleSeconds);
            Assert.False(userSettings.NativeNotifications.ShowActionButtons);
            Assert.True(userSettings.NativeNotifications.Categories.ConnectionStatus);
            Assert.True(userSettings.NativeNotifications.Categories.ReviewUpdates);

            string json = File.ReadAllText(tempFile);
            Assert.Contains("\"NativeNotifications\"", json, StringComparison.Ordinal);
            Assert.Contains("\"DeliveryMode\": 1", json, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    private static async Task<bool> InvokeOnOkAsync(SettingsDialogViewModel viewModel)
    {
        var task = (Task<bool>)(OnOkAsyncMethod.Invoke(viewModel, []) ??
            throw new InvalidOperationException("OnOKAsync returned null."));
        return await task;
    }

    private sealed class StubAutoRefreshService : IAutoRefreshService
    {
        public bool IsEnabled => false;
        public int IntervalMinutes => AutoRefreshSettings.DefaultIntervalMinutes;
        public bool IsRefreshing => false;
        public event EventHandler? SettingsChanged;

        public void Dispose()
        {
        }

        public void Start()
        {
        }

        public void Stop()
        {
        }

        public void UpdateSettings(bool enabled, int intervalMinutes)
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }

        public void RefreshNow()
        {
        }
    }

    private sealed class EmptyContextMenuRegistry : IContextMenuRegistry
    {
        public IReadOnlyList<ContextMenuCommandDescriptor> GetCommands(ContextMenuContext context) => [];

        public bool TryResolveContext(object? contextDataContext, IReadOnlyList<object> selectedItems, out ContextMenuContext context)
        {
            context = ContextMenuContext.Unknown;
            return false;
        }

        public bool TryResolveCommandId(ContextMenuContext context, MenuItem menuItem, out string commandId)
        {
            commandId = string.Empty;
            return false;
        }
    }

    private sealed class StubNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Notification, bool> NotifyInteraction { get; } = new();

        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyAsync(AppNotificationRequest request) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
