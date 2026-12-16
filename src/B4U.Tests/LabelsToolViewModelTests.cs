using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Workflows;
using B4U.State;
using B4U.ViewModels.Tools;
using B4U.ViewModels;
using ReactiveUI;
using Serilog;
using System.IO;
using System.Collections.Generic;

namespace B4U.Tests;

public sealed class LabelsToolViewModelTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task LazyLoad_OnVisible_LoadsLabelsOnce()
    {
        var svc = new RecordingPerforceService();
        var vm = CreateViewModel(svc);

        vm.IsActive = true;
        await Task.Delay(300);

        Assert.True(svc.LabelsCommandCount >= 1);
        Assert.Single(vm.DisplayableLabels);
        int loadedCount = svc.LabelsCommandCount;

        vm.IsSelected = true;
        await Task.Delay(150);

        Assert.Equal(loadedCount, svc.LabelsCommandCount);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task FilterChanges_TriggerRefreshAndApplyNameFilter()
    {
        var svc = new RecordingPerforceService();
        svc.LabelsOutput = """
{"label":"rel-A","owner":"alice","description":"release one","access":1,"update":2}
{"label":"dev-B","owner":"alice","description":"developer label","access":1,"update":2}
""";
        var vm = CreateViewModel(svc);

        vm.IsActive = true;
        await Task.Delay(300);
        Assert.Equal(2, vm.DisplayableLabels.Count);

        vm.NameFilter = "rel-";
        await Task.Delay(350);

        Assert.Single(vm.DisplayableLabels);
        Assert.Equal("rel-A", vm.DisplayableLabels[0].Label);
        Assert.True(svc.LabelsCommandCount >= 2);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task Selection_LoadsSpecAndFilesOnce()
    {
        var svc = new RecordingPerforceService();
        var vm = CreateViewModel(svc);

        vm.IsActive = true;
        await Task.Delay(300);

        vm.LabelsSource.RowSelection?.Select(0);
        await Task.Delay(250);

        Assert.NotNull(vm.SelectedLabelSpec);
        Assert.Equal(1, svc.LabelSpecCommandCount);

        vm.SelectedTabIndex = 1;
        await Task.Delay(250);

        Assert.Single(vm.SelectedLabelFiles);
        Assert.Equal(1, svc.LabelFilesCommandCount);

        vm.SelectedTabIndex = 0;
        vm.SelectedTabIndex = 1;
        await Task.Delay(250);

        Assert.Equal(1, svc.LabelFilesCommandCount);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void ResetForConnectionChange_ClearsState()
    {
        var svc = new RecordingPerforceService();
        var vm = CreateViewModel(svc);

        vm.AllLabels.Add(new B4U.Perforce.Records.LabelRecord { Label = "rel-A" });
        vm.DisplayableLabels.Add(new B4U.Perforce.Records.LabelRecord { Label = "rel-A" });
        vm.StatusText = "loaded";

        vm.ResetForConnectionChange();

        Assert.Empty(vm.AllLabels);
        Assert.Empty(vm.DisplayableLabels);
        Assert.Null(vm.SelectedLabel);
        Assert.Null(vm.SelectedLabelSpec);
        Assert.Empty(vm.SelectedLabelFiles);
        Assert.Equal("No labels loaded.", vm.StatusText);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task SyncSelectedLabel_UsesSelectedFilePath()
    {
        var svc = new RecordingPerforceService();
        var workflow = new RecordingLabelWorkflowService();
        var vm = CreateViewModel(svc, workflow);

        vm.IsActive = true;
        await Task.Delay(300);
        vm.LabelsSource.RowSelection?.Select(0);
        await Task.Delay(250);
        vm.SelectedTabIndex = 1;
        await Task.Delay(250);
        vm.LabelFilesGrid.FilesSource.RowSelection?.Select(0);

        vm.SyncSelectedLabelCommand.Execute().Subscribe();
        await Task.Delay(100);

        Assert.Equal("rel-A", workflow.LastSyncLabelName);
        Assert.Single(workflow.LastSyncPaths);
        Assert.Equal("//depot/main/a.txt", workflow.LastSyncPaths[0]);
    }

    private static LabelsToolViewModel CreateViewModel(RecordingPerforceService svc, ILabelWorkflowService? workflow = null)
    {
        var settings = new UserSettings(Path.Combine(Path.GetTempPath(), $"b4u-test-{Guid.NewGuid():N}.json"));
        var appState = new AppState();
        var manager = new ConnectionManager(new LoggerConfiguration().CreateLogger(), appState, svc, settings)
        {
            ActiveConnection = new ConnectionInfo("Test", "ssl:1666", "alice", "ws", null)
        };

        return new LabelsToolViewModel(
            new LoggerConfiguration().CreateLogger(),
            svc,
            new NullNotificationService(),
            workflow ?? new NoOpLabelWorkflowService(),
            new NullClipboardService(),
            manager,
            settings);
    }

    private sealed class RecordingPerforceService : PerforceService
    {
        public RecordingPerforceService() : base(new LoggerConfiguration().CreateLogger())
        {
        }

        public int LabelsCommandCount { get; private set; }
        public int LabelSpecCommandCount { get; private set; }
        public int LabelFilesCommandCount { get; private set; }

        public string LabelsOutput { get; set; } = """
{"label":"rel-A","owner":"alice","description":"release one","access":1,"update":2}
""";

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            if (string.Equals(command, "labels", StringComparison.Ordinal))
            {
                LabelsCommandCount++;
                return Task.FromResult<string?>(LabelsOutput);
            }

            if (string.Equals(command, "info", StringComparison.Ordinal))
            {
                return Task.FromResult<string?>(
                    """{"serverVersion":"P4D/LINUX26X86_64/2025.1/0000000","serverServices":"standard","userName":"alice","clientName":"ws"}""");
            }

            return Task.FromResult<string?>(null);
        }

        public override Task<string?> RunRawAsync(string command, params string[] args)
        {
            if (string.Equals(command, "label", StringComparison.Ordinal) && args.Length >= 2 && args[0] == "-o")
            {
                LabelSpecCommandCount++;
                return Task.FromResult<string?>("""
Label: rel-A
Owner: alice
Description:
	release one
Options: unlocked noautoreload
Revision:
ServerID:
View:
	//depot/main/...
""");
            }

            if (string.Equals(command, "files", StringComparison.Ordinal))
            {
                LabelFilesCommandCount++;
                return Task.FromResult<string?>("//depot/main/a.txt#3 - edit change 1234 (text)");
            }

            return Task.FromResult<string?>(null);
        }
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

    private sealed class RecordingLabelWorkflowService : ILabelWorkflowService
    {
        public string? LastSyncLabelName { get; private set; }
        public IReadOnlyList<string> LastSyncPaths { get; private set; } = [];

        public Task<bool> CreateLabelAsync() => Task.FromResult(false);
        public Task<bool> EditLabelAsync(string labelName) => Task.FromResult(false);
        public Task<bool> CloneLabelAsync(string labelName) => Task.FromResult(false);
        public Task<bool> DeleteLabelAsync(LabelRecord label) => Task.FromResult(false);
        public Task<bool> TagWithLabelAsync(LabelTagSource source) => Task.FromResult(false);
        public Task ShowLabelFileInNavigatorAsync(FilesFileRecord file) => Task.CompletedTask;
        public Task ShowLabelFileInHistoryAsync(FilesFileRecord file) => Task.CompletedTask;
        public Task DiffLabelFileAgainstWorkspaceAsync(FilesFileRecord file) => Task.CompletedTask;

        public Task<bool> SyncToLabelAsync(string labelName, IReadOnlyList<string>? selectedDepotPaths = null)
        {
            LastSyncLabelName = labelName;
            LastSyncPaths = selectedDepotPaths ?? [];
            return Task.FromResult(true);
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
