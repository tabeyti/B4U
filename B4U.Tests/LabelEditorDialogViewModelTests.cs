using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using ReactiveUI;
using Serilog;
using System.Reactive.Linq;

namespace B4U.Tests;

public sealed class LabelEditorDialogViewModelTests
{
    [Fact]
    public async Task Validate_Fails_WhenLabelNameMissing()
    {
        var vm = new LabelEditorDialogViewModel(
            new LoggerConfiguration().CreateLogger(),
            new NullNotificationService(),
            "alice",
            LabelEditorMode.Create);
        vm.LabelName = " ";

        await vm.OKCommand.Execute().FirstAsync();

        Assert.NotEqual(true, vm.DialogResult);
        Assert.Contains("required", vm.ValidationMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Validate_Fails_WhenViewIsEmpty()
    {
        var vm = new LabelEditorDialogViewModel(
            new LoggerConfiguration().CreateLogger(),
            new NullNotificationService(),
            "alice",
            LabelEditorMode.Create);
        vm.LabelName = "rel-1";
        vm.ViewText = " ";

        await vm.OKCommand.Execute().FirstAsync();

        Assert.NotEqual(true, vm.DialogResult);
        Assert.Contains("view line", vm.ValidationMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildSpec_UsesOptionsAndRevisionByType()
    {
        var vm = new LabelEditorDialogViewModel(
            new LoggerConfiguration().CreateLogger(),
            new NullNotificationService(),
            "alice",
            LabelEditorMode.Create);
        vm.LabelName = "rel-1";
        vm.Owner = "alice";
        vm.IsLocked = true;
        vm.IsAutoreload = false;
        vm.IsAutomatic = true;
        vm.Revision = "@1234";
        vm.ViewText = "//depot/main/...\r\n";

        var spec = vm.BuildSpec();

        Assert.Equal("rel-1", spec.Label);
        Assert.Equal("locked noautoreload", spec.Options);
        Assert.Equal("@1234", spec.Revision);
        Assert.Equal("//depot/main/...", spec.ViewText);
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
}
