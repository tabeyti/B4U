using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Workflows;
using B4U.State;
using B4U.ViewModels.Tools;
using B4U.Views.Tools;
using ReactiveUI;
using Serilog;
using System.Collections.Generic;
using System.IO;

namespace B4U.Tests;

public sealed class LabelsToolViewTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void View_CreatesWithCompiledBindings()
    {
        var settings = new UserSettings(Path.Combine(Path.GetTempPath(), $"b4u-test-{Guid.NewGuid():N}.json"));
        var vm = new LabelsToolViewModel(
            new LoggerConfiguration().CreateLogger(),
            new StubPerforceService(),
            new NullNotificationService(),
            new NoOpLabelWorkflowService(),
            new NullClipboardService(),
            new ConnectionManager(
                new LoggerConfiguration().CreateLogger(),
                new AppState(),
                new StubPerforceService(),
                settings),
            settings);

        var view = new LabelsToolView
        {
            DataContext = vm
        };

        Assert.NotNull(view);
        Assert.Same(vm, view.DataContext);
    }

    private sealed class NoOpLabelWorkflowService : ILabelWorkflowService
    {
        public Task<bool> CreateLabelAsync() => Task.FromResult(false);
        public Task<bool> EditLabelAsync(string labelName) => Task.FromResult(false);
        public Task<bool> CloneLabelAsync(string labelName) => Task.FromResult(false);
        public Task<bool> DeleteLabelAsync(LabelRecord label) => Task.FromResult(false);
        public Task<bool> TagWithLabelAsync(LabelTagSource source) => Task.FromResult(false);
        public Task<bool> SyncToLabelAsync(string labelName, IReadOnlyList<string>? selectedDepotPaths = null) => Task.FromResult(false);
        public Task ShowLabelFileInNavigatorAsync(FilesFileRecord file) => Task.CompletedTask;
        public Task ShowLabelFileInHistoryAsync(FilesFileRecord file) => Task.CompletedTask;
        public Task DiffLabelFileAgainstWorkspaceAsync(FilesFileRecord file) => Task.CompletedTask;
    }

    private sealed class StubPerforceService : PerforceService
    {
        public StubPerforceService() : base(new LoggerConfiguration().CreateLogger())
        {
        }
    }

    private sealed class NullNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }

    private sealed class NullClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }
}
