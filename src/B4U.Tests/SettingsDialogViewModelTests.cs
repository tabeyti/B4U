using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using B4U.Configuration;
using B4U.Models;
using B4U.Models.Notifications;
using B4U.Models.ContextMenus;
using B4U.Perforce;
using B4U.Services;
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
            var viewModel = CreateViewModel(userSettings, perforceService);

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
            var viewModel = CreateViewModel(userSettings, perforceService);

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

    [Fact]
    public async Task SavingSettings_PersistsShellBarLocationsIndependently()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"b4u-settings-{Guid.NewGuid():N}.json");

        try
        {
            var userSettings = new UserSettings(tempFile);
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger());
            var viewModel = CreateViewModel(userSettings, perforceService);

            viewModel.LayoutListLocation = ShellBarLocation.None;
            viewModel.ToolListLocation = ShellBarLocation.Left;
            viewModel.ExternalToolListLocation = ShellBarLocation.Right;
            viewModel.ShowLayoutListIcons = false;
            viewModel.ShowToolListIcons = false;
            viewModel.ShowExternalToolListIcons = true;

            bool result = await InvokeOnOkAsync(viewModel);

            Assert.True(result);
            Assert.Equal(ShellBarLocation.None, userSettings.LayoutListLocation);
            Assert.Equal(ShellBarLocation.Left, userSettings.ToolListLocation);
            Assert.Equal(ShellBarLocation.Right, userSettings.ExternalToolListLocation);
            Assert.False(userSettings.ShowLayoutListIcons);
            Assert.False(userSettings.ShowToolListIcons);
            Assert.True(userSettings.ShowExternalToolListIcons);

            string json = File.ReadAllText(tempFile);
            Assert.Contains("\"LayoutListLocation\"", json, StringComparison.Ordinal);
            Assert.Contains("\"ToolListLocation\"", json, StringComparison.Ordinal);
            Assert.Contains("\"ExternalToolListLocation\"", json, StringComparison.Ordinal);
            Assert.Contains("\"ShowLayoutListIcons\"", json, StringComparison.Ordinal);
            Assert.Contains("\"ShowToolListIcons\"", json, StringComparison.Ordinal);
            Assert.Contains("\"ShowExternalToolListIcons\"", json, StringComparison.Ordinal);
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
    public void ResetAllGeneratedShaderParameters_RestoresSelectedShaderDefaults()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"b4u-settings-{Guid.NewGuid():N}.json");

        try
        {
            var userSettings = new UserSettings(tempFile);
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger());
            SettingsDialogViewModel viewModel = CreateViewModel(userSettings, perforceService);
            Assert.NotEmpty(viewModel.GeneratedShaderParameters);
            foreach (ShaderParameterViewModel parameter in viewModel.GeneratedShaderParameters)
            {
                parameter.Value = parameter.Maximum;
            }

            ((System.Windows.Input.ICommand)viewModel.ResetAllGeneratedShaderParametersCommand).Execute(null);

            Assert.All(
                viewModel.GeneratedShaderParameters,
                parameter => Assert.Equal(parameter.Definition.DefaultValue, parameter.Value));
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

    private static SettingsDialogViewModel CreateViewModel(UserSettings userSettings, PerforceService perforceService)
    {
        ILogger logger = new LoggerConfiguration().CreateLogger();
        var commandLogService = new StubCommandLogService();
        var swarmCommandLogService = new StubSwarmCommandLogService();
        var diagnosticsTelemetryService = new DiagnosticsTelemetryService(
            userSettings,
            logger,
            commandLogService,
            swarmCommandLogService,
            new DispatcherLatencyMonitor(logger));

        return new SettingsDialogViewModel(
            userSettings,
            new StubAutoRefreshService(),
            perforceService,
            new EmptyContextMenuRegistry(),
            new ContextMenuSettingsService(userSettings),
            null,
            new StubNotificationService(),
            diagnosticsTelemetryService,
            logger);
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

    private sealed class StubCommandLogService : ICommandLogService
    {
        // This settings test only needs command counts and clearing. The remaining
        // interface events are intentionally inert instead of pretending to publish.
        public event EventHandler? ActiveCommandsChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<CommandLogEntry>? EntryAdded
        {
            add { }
            remove { }
        }

        public event EventHandler<CommandLogEntry>? EntryUpdated
        {
            add { }
            remove { }
        }

        public event EventHandler? Cleared;
        public int ActiveCommandCount => 0;
        public IReadOnlyList<CommandLogEntry> GetEntriesSnapshot() => [];
        public void Clear() => Cleared?.Invoke(this, EventArgs.Empty);
        public bool RequestCancellation(Guid commandId) => false;
    }

    private sealed class StubSwarmCommandLogService : ISwarmCommandLogService
    {
        // This settings test only needs request counts and clearing. The remaining
        // interface events are intentionally inert instead of pretending to publish.
        public event EventHandler? ActiveRequestsChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<SwarmCommandLogEntry>? EntryAdded
        {
            add { }
            remove { }
        }

        public event EventHandler<SwarmCommandLogEntry>? EntryUpdated
        {
            add { }
            remove { }
        }

        public event EventHandler? Cleared;
        public int ActiveRequestCount => 0;
        public IReadOnlyList<SwarmCommandLogEntry> GetEntriesSnapshot() => [];
        public void Clear() => Cleared?.Invoke(this, EventArgs.Empty);
        public Guid RecordRequestStart(string httpMethod, string requestPath, string serverUrl, string apiVersion) => Guid.NewGuid();
        public void RecordRequestComplete(Guid requestId, int? httpStatusCode, long durationMs, string? responseBody, string? errorMessage)
        {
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
