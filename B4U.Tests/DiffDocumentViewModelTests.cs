using B4U.Common;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using ReactiveUI;
using Serilog;
using System.Threading.Tasks;

namespace B4U.Tests;

/// <summary>
/// Tests for DiffDocumentViewModel state management and request routing.
/// These tests verify the ViewModel behaves correctly without requiring
/// actual Perforce connections or UI rendering.
/// </summary>
public sealed class DiffDocumentViewModelTests
{
    [Fact]
    public void Constructor_InitializesWithDefaultState()
    {
        var vm = CreateViewModel();

        Assert.Equal(DiffDocumentViewModel.DefaultTitle, vm.Title);
        Assert.Equal("No file selected", vm.DiffDisplayLabel);
        Assert.Equal(string.Empty, vm.DiffDisplayTooltip);
        Assert.Equal("No comparison loaded", vm.DiffDescription);
        Assert.Equal(string.Empty, vm.DiffDescriptionTooltip);
        Assert.Equal(5, vm.NumberOfContextLines);
        Assert.False(vm.IsLoading);
        Assert.False(vm.CanRevertSelection);
        Assert.Equal(AppIconKeys.ToolDiff, vm.IconKey);
    }

    [Fact]
    public void Reset_ClearsStateToDefaults()
    {
        var vm = CreateViewModel();

        // Simulate some state
        vm.Reset();

        Assert.Equal("No file selected", vm.DiffDisplayLabel);
        Assert.Equal(string.Empty, vm.DiffDisplayTooltip);
        Assert.Equal("No comparison loaded", vm.DiffDescription);
        Assert.Equal(string.Empty, vm.DiffDescriptionTooltip);
        Assert.False(vm.CanRevertSelection);
        Assert.False(vm.IsLoading);
        Assert.Empty(vm.Cache);
    }

    [Fact]
    public void NumberOfContextLinesValue_ParsesNumericValues()
    {
        var vm = CreateViewModel();

        vm.NumberOfContextLinesValue = "20";
        Assert.Equal(20, vm.NumberOfContextLines);

        vm.NumberOfContextLinesValue = "100";
        Assert.Equal(100, vm.NumberOfContextLines);
    }

    [Fact]
    public void NumberOfContextLinesValue_Full_SetsLargeValue()
    {
        var vm = CreateViewModel();

        vm.NumberOfContextLinesValue = "Full";

        Assert.Equal(99999, vm.NumberOfContextLines);
    }

    [Fact]
    public void NumberOfContextLinesValue_InvalidValue_DefaultsToFive()
    {
        var vm = CreateViewModel();

        vm.NumberOfContextLinesValue = "invalid";

        Assert.Equal(5, vm.NumberOfContextLines);
    }

    [Fact]
    public async Task Update_WithFileDiff_UpdatesDisplayLabel()
    {
        var vm = CreateViewModel();
        var diff = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true,
            Text = "@@ -1,1 +1,1 @@\n-old\n+new"
        };

        await vm.Update(diff);

        Assert.Contains("foo.cs", vm.DiffDisplayLabel);
        Assert.Equal("foo.cs#1 vs foo.cs#2", vm.DiffDescription);
        Assert.Equal("//depot/main/foo.cs#1 vs //depot/main/foo.cs#2", vm.DiffDescriptionTooltip);
        Assert.Equal($"{DiffDocumentViewModel.DefaultTitle}: foo.cs#2", vm.Title);
    }

    [Fact]
    public async Task Update_WithFileDiff_SetsCanRevertSelection_ForNonDiff2()
    {
        var vm = CreateViewModel();
        var diff = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs",
            RightFile = "//depot/main/foo.cs",
            IsDiff2 = false
        };

        await vm.Update(diff);

        Assert.True(vm.CanRevertSelection);
    }

    [Fact]
    public async Task Update_WithFileDiff_DisablesRevertSelection_ForDiff2()
    {
        var vm = CreateViewModel();
        var diff = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true
        };

        await vm.Update(diff);

        Assert.False(vm.CanRevertSelection);
    }

    [Fact]
    public async Task ProcessDiffRequestAsync_SubmittedChange_WithMissingChangeNumber_DoesNotThrow()
    {
        var vm = CreateViewModel();
        var request = new DiffRequest
        {
            Type = DiffRequestType.SubmittedChange,
            DepotFile = "//depot/main/foo.cs",
            ChangeNumber = null // Missing change number
        };

        // Should not throw, just return early
        await vm.ProcessDiffRequestAsync(request);

        // State should remain unchanged
        Assert.Equal("No file selected", vm.DiffDisplayLabel);
        Assert.Equal("Diff comparison", vm.DiffDescription);
    }

    [Fact]
    public async Task ProcessDiffRequestAsync_Explicit_WithMissingSpecs_DoesNotThrow()
    {
        var vm = CreateViewModel();
        var request = new DiffRequest
        {
            Type = DiffRequestType.Explicit,
            DepotFile = "//depot/main/foo.cs",
            LeftSpec = null,
            RightSpec = null
        };

        await vm.ProcessDiffRequestAsync(request);

        Assert.Equal("No file selected", vm.DiffDisplayLabel);
    }

    private static DiffDocumentViewModel CreateViewModel()
    {
        return new DiffDocumentViewModel(
            new FakeLogger(),
            new PerforceService(new FakeLogger()),
            new FakeClipboardService(),
            new FakeNotificationService());
    }

    private sealed class FakeLogger : ILogger
    {
        public void Write(Serilog.Events.LogEvent logEvent) { }
    }

    private sealed class FakeClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class FakeNotificationService : INotificationService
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
