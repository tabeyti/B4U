using System.Linq;
using System.Threading.Tasks;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using Dock.Serializer;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

/// <summary>
/// Tests for DiffToolViewModel document-host behavior.
/// </summary>
public sealed class DiffToolViewModelTests
{
    [Fact]
    public async Task OpenRequestAsSnapshotAsync_DuplicateRequest_ReusesExistingDocument()
    {
        var viewModel = CreateViewModel();
        var request = DiffRequest.ForExplicitDiff("//depot/main/foo.cs#1", "//depot/main/foo.cs#2");

        await viewModel.OpenRequestAsSnapshotAsync(request);
        await viewModel.OpenRequestAsSnapshotAsync(request);

        var documents = viewModel.DocumentDock!.VisibleDockables!.OfType<DiffDocumentViewModel>().ToList();

        Assert.Equal(2, documents.Count);
        Assert.Single(documents.Where(document => !document.IsLivePreview));
        Assert.Same(documents.Single(document => !document.IsLivePreview), viewModel.ActiveDocument);
    }

    [Fact]
    public async Task Update_DuplicateFileDiff_ReusesExistingSnapshot()
    {
        var viewModel = CreateViewModel();
        var diff = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true,
            NumContextLines = 5,
            Text = "@@ -1,1 +1,1 @@\n-old\n+new"
        };

        await viewModel.Update(diff);
        await viewModel.Update(diff);

        var documents = viewModel.DocumentDock!.VisibleDockables!.OfType<DiffDocumentViewModel>().ToList();

        Assert.Equal(2, documents.Count);
        Assert.Single(documents.Where(document => !document.IsLivePreview));
        Assert.Same(documents.Single(document => !document.IsLivePreview), viewModel.ActiveDocument);
    }

    [Fact]
    public async Task Update_SameDiffDifferentContextLines_ReusesExistingSnapshot()
    {
        var viewModel = CreateViewModel();
        var first = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true,
            NumContextLines = 5,
            Text = "@@ -1,1 +1,1 @@\n-old\n+new"
        };

        var second = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true,
            NumContextLines = 20,
            Text = "@@ -1,1 +1,1 @@\n-old\n+new"
        };

        await viewModel.Update(first);
        await viewModel.Update(second);

        var documents = viewModel.DocumentDock!.VisibleDockables!.OfType<DiffDocumentViewModel>().ToList();

        Assert.Equal(2, documents.Count);
        Assert.Single(documents.Where(document => !document.IsLivePreview));
    }

    [Fact]
    public async Task OpenRequestAsSnapshotAsync_ExplicitRequest_ReusesMatchingRawDiffSnapshot()
    {
        var viewModel = CreateViewModel();
        var diff = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true,
            NumContextLines = 5,
            Text = "@@ -1,1 +1,1 @@\n-old\n+new"
        };

        await viewModel.Update(diff);
        await viewModel.OpenRequestAsSnapshotAsync(DiffRequest.ForExplicitDiff("//depot/main/foo.cs#1", "//depot/main/foo.cs#2"));

        var documents = viewModel.DocumentDock!.VisibleDockables!.OfType<DiffDocumentViewModel>().ToList();

        Assert.Equal(2, documents.Count);
        Assert.Single(documents.Where(document => !document.IsLivePreview));
        Assert.Same(documents.Single(document => !document.IsLivePreview), viewModel.ActiveDocument);
    }

    [Fact]
    public async Task CloseActiveDocumentCommand_WithSnapshotActive_ClosesSnapshotAndFallsBackToPreview()
    {
        var viewModel = CreateViewModel();
        var diff = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true,
            NumContextLines = 5,
            Text = "@@ -1,1 +1,1 @@\n-old\n+new"
        };

        await viewModel.Update(diff);

        viewModel.CloseActiveDocumentCommand.Execute().Subscribe();

        var documents = viewModel.DocumentDock!.VisibleDockables!.OfType<DiffDocumentViewModel>().ToList();

        Assert.Single(documents);
        Assert.True(documents[0].IsLivePreview);
        Assert.Same(documents[0], viewModel.ActiveDocument);
    }

    [Fact]
    public async Task SerializeLayout_WithOpenDiffSnapshots_PersistsOnlyOuterDiffTool()
    {
        var viewModel = CreateViewModel();
        var diff = new FileDiff
        {
            LeftFile = "//depot/main/foo.cs#1",
            RightFile = "//depot/main/foo.cs#2",
            IsDiff2 = true,
            NumContextLines = 5,
            Text = "@@ -1,1 +1,1 @@\n-old\n+new"
        };

        await viewModel.Update(diff);

        var factory = new Factory();
        var toolDock = new ToolDock
        {
            Id = "ToolDock",
            VisibleDockables = factory.CreateList<IDockable>(viewModel),
            ActiveDockable = viewModel,
            DefaultDockable = viewModel
        };

        var root = factory.CreateRootDock();
        root.Id = "Root";
        root.VisibleDockables = factory.CreateList<IDockable>(toolDock);
        root.ActiveDockable = toolDock;
        root.DefaultDockable = toolDock;

        factory.InitLayout(root);

        var serializer = new DockSerializer(new SingletonServiceProvider(viewModel));
        string json = serializer.Serialize(root);

        Assert.Contains("\"$type\": \"B4U.ViewModels.Tools.DiffToolViewModel, B4U\"", json);
        Assert.DoesNotContain("DiffDocumentViewModel", json);
        Assert.DoesNotContain("DiffPreview", json);
        Assert.DoesNotContain("DiffDocuments", json);

        IRootDock? restored = serializer.Deserialize<IRootDock>(json);
        ToolDock restoredToolDock = Assert.IsType<ToolDock>(Assert.Single(restored!.VisibleDockables!));
        DiffToolViewModel restoredDiffTool = Assert.IsType<DiffToolViewModel>(Assert.Single(restoredToolDock.VisibleDockables!));
        Assert.Same(viewModel, restoredDiffTool);
    }

    private static DiffToolViewModel CreateViewModel()
    {
        return new DiffToolViewModel(
            new FakeLogger(),
            new PerforceService(new FakeLogger()),
            new FakeClipboardService(),
            new FakeNotificationService());
    }

    private sealed class SingletonServiceProvider(object service) : IServiceProvider
    {
        public object? GetService(System.Type serviceType)
        {
            return serviceType == typeof(DiffToolViewModel) ? service : null;
        }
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
        public Task NotifyError(System.Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
