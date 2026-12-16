using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Optris.Icons.Avalonia.MaterialDesign;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;

namespace B4U.Tests;

public sealed class FileContextMenuServiceTests
{
    static FileContextMenuServiceTests()
    {
        Optris.Icons.Avalonia.IconProvider.Current.Register<MaterialDesignIconProvider>();
    }

    [Fact]
    public void BuildFor_SubmittedChange_IncludesExpectedFileActions()
    {
        var relay = new FakeCommandRelay();
        var clipboard = new FakeClipboardService();
        var notifications = new FakeNotificationService();
        var service = CreateService(relay, clipboard, notifications);

        var selected = new object[]
        {
            new DescribeFile { DepotFile = "//depot/main/a.txt" }
        };

        var context = CreateUninitialized<ChangeDetailsViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);

        var headers = flyout.Items
            .OfType<MenuItem>()
            .Select(i => i.Header?.ToString())
            .ToList();

        Assert.Contains("Open", headers);
        Assert.Contains("Show in Navigator", headers);
        Assert.Contains("Show in History", headers);
        Assert.Contains("Show in Revision Graph", headers);
        Assert.Contains("Diff against previous", headers);
        Assert.Contains("Diff against workspace", headers);
        Assert.Contains("Diff against latest revision", headers);
        Assert.Contains("Copy depot path", headers);
    }

    [Fact]
    public async Task OpenedFilesDiffAgainstHaveRevision_QueuesPendingDiffRequest()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false)
        };

        var context = CreateUninitialized<OpenedFilesGridViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem item = FindMenuItem(flyout, "Diff against have");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        DiffRequest request = Assert.Single(relay.ShownDiffRequests);
        Assert.Equal(DiffRequestType.PendingFile, request.Type);
        Assert.Equal("//depot/main/a.txt", request.DepotFile);
    }

    [Fact]
    public async Task ShelveMenuClick_AppliesReturnedRefreshPlan()
    {
        var relay = new FakeCommandRelay
        {
            ShelveResult = new CommandResult
            {
                Success = true,
                Refresh = new RefreshPlan().AddShelved("12345")
            }
        };

        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false)
        };

        var context = CreateUninitialized<OpenedFilesGridViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem shelveItem = FindMenuItem(flyout, "Shelve");

        shelveItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Single(relay.ShelveFilesCalls);
        Assert.Single(relay.AppliedRefreshPlans);

        RefreshPlan applied = Assert.Single(relay.AppliedRefreshPlans);
        Assert.Empty(applied.OpenedChanges);
        Assert.Single(applied.ShelvedChanges);
        Assert.Contains("12345", applied.ShelvedChanges);
    }

    [Fact]
    public async Task SubmittedChangeCopyDepotPaths_CopiesAllSelectedPaths()
    {
        var relay = new FakeCommandRelay();
        var clipboard = new FakeClipboardService();
        var service = CreateService(relay, clipboard, new FakeNotificationService());

        var selected = new object[]
        {
            new DescribeFile { DepotFile = "//depot/main/a.txt" },
            new DescribeFile { DepotFile = "//depot/main/b.txt" }
        };

        var context = CreateUninitialized<ChangeDetailsViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem copyItem = FindMenuItem(flyout, "Copy depot paths");

        copyItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt" + Environment.NewLine + "//depot/main/b.txt", clipboard.LastText);
    }

    [Fact]
    public async Task SubmittedChangeDiffAgainstPrevious_QueuesSubmittedDiffRequest()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            new DescribeFile { DepotFile = "//depot/main/a.txt", Rev = "7" }
        };

        var context = CreateUninitialized<ChangeDetailsViewModel>();
        context.ChangeNumber = "12345";
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem item = FindMenuItem(flyout, "Diff against previous");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        DiffRequest request = Assert.Single(relay.ShownDiffRequests);
        Assert.Equal(DiffRequestType.SubmittedChange, request.Type);
        Assert.Equal("//depot/main/a.txt", request.DepotFile);
        Assert.Equal("12345", request.ChangeNumber);
    }

    [Fact]
    public async Task SubmittedChangeDiffAgainstWorkspace_UsesClickedRevision()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            new DescribeFile { DepotFile = "//depot/main/a.txt", Rev = "7" }
        };

        var context = CreateUninitialized<ChangeDetailsViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem item = FindMenuItem(flyout, "Diff against workspace");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt#7", relay.LastWorkspaceDiffSpec);
    }

    [Fact]
    public async Task SubmittedChangeTagWithLabel_DelegatesToRelay()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            new DescribeFile { DepotFile = "//depot/main/a.txt", Rev = "7" }
        };

        var context = CreateUninitialized<ChangeDetailsViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem item = FindMenuItem(flyout, "Tag with Label...");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Single(relay.LastTagSubmittedFiles);
        Assert.Equal("//depot/main/a.txt", relay.LastTagSubmittedFiles[0].DepotFile);
    }

    [Fact]
    public async Task ShelvedFilesDiffAgainstHaveRevision_UsesShelvedHaveCommand()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateShelvedFile("//depot/main/a.txt", "12345", "7")
        };

        var context = CreateUninitialized<ShelvedFilesGridViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem item = FindMenuItem(flyout, "Diff against have");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt", relay.LastShelvedHaveDepotFile);
    }

    [Fact]
    public async Task ShelvedFilesDiffAgainstLatestRevision_UsesShelvedHeadCommand()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateShelvedFile("//depot/main/a.txt", "12345", "7")
        };

        var context = CreateUninitialized<ShelvedFilesGridViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem item = FindMenuItem(flyout, "Diff against latest");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt", relay.LastShelvedHeadDepotFile);
    }

    [Fact]
    public void BuildFor_OpenedFiles_AllUnresolved_EnablesResolve()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: true),
            CreatePendingFile("//depot/main/b.txt", "12345", isUnresolved: true)
        };

        var context = CreateUninitialized<OpenedFilesGridViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem resolveItem = FindMenuItem(flyout, "Resolve 2 files");

        Assert.True(resolveItem.IsEnabled);
    }

    [Fact]
    public void BuildFor_OpenedFiles_MixedResolveState_DisablesResolve()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: true),
            CreatePendingFile("//depot/main/b.txt", "12345", isUnresolved: false)
        };

        var context = CreateUninitialized<OpenedFilesGridViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem resolveItem = FindMenuItem(flyout, "Resolve...");

        Assert.False(resolveItem.IsEnabled);
    }

    [Fact]
    public async Task OpenedFilesGetLatest_UsesOpenedFileSyncPath()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false),
            CreatePendingFile("//depot/main/b.txt", "12345", isUnresolved: false)
        };

        var context = CreateUninitialized<OpenedFilesGridViewModel>();
        MenuFlyout flyout = service.BuildFor(context, selected);
        MenuItem getLatestItem = FindMenuItem(flyout, "Get Latest");

        getLatestItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt", "//depot/main/b.txt"], relay.LastSyncToHeadPaths);
    }

    [Fact]
    public void BuildFor_WorkspaceNavigator_IncludesDepotParityActions()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath, "//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        List<string?> headers = flyout.Items
            .OfType<MenuItem>()
            .Select(i => i.Header?.ToString())
            .ToList();

        Assert.Contains("Checkout", headers);
        Assert.DoesNotContain("Checkout and Open", headers);
        Assert.Contains("Mark for Add", headers);
        Assert.Contains("Mark for Delete", headers);
        Assert.Contains("Revert", headers);
        Assert.Contains("Remove from Workspace", headers);
        Assert.Contains("Get Latest", headers);
        Assert.Contains("Get Revision...", headers);
        Assert.Contains("Reconcile...", headers);
        Assert.Contains("Submit...", headers);
        Assert.Contains("Refresh Selection", headers);
        Assert.Contains("Open", headers);
        Assert.Contains("Show in History", headers);
        Assert.Contains("Show in Revision Graph", headers);
        Assert.Contains("Show in Swarm", headers);
        Assert.Contains("Diff against latest revision", headers);
        Assert.Contains("Add Bookmark", headers);
        Assert.Contains("Copy depot path", headers);
        Assert.Contains("Copy local path", headers);
    }

    [Fact]
    public void BuildFor_DepotNavigator_IncludesCheckoutAndOpenForSingleFile()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateDepotFile("//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        List<string?> headers = flyout.Items
            .OfType<MenuItem>()
            .Select(i => i.Header?.ToString())
            .ToList();

        Assert.Contains("Checkout and Open", headers);
        Assert.Contains("Submit...", headers);
        Assert.Contains("Refresh Selection", headers);
    }

    [Fact]
    public void BuildFor_DepotNavigator_UsesSubmitOverrideLabel()
    {
        var relay = new FakeCommandRelay
        {
            SubmitOverrideTool = new ExternalToolDefinition
            {
                Id = "submit-tool",
                Name = "P4V Submit"
            }
        };
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateDepotFile("//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        List<string?> headers = flyout.Items
            .OfType<MenuItem>()
            .Select(i => i.Header?.ToString())
            .ToList();

        Assert.Contains("Submit via P4V Submit...", headers);
        Assert.DoesNotContain("Submit...", headers);
    }

    [Fact]
    public async Task DepotNavigatorCheckoutAndOpen_ChecksOutThenOpensFile()
    {
        var relay = new FakeCommandRelay
        {
            CheckoutResult = new CommandResult
            {
                Success = true,
                Refresh = new RefreshPlan().AddOpened("12345")
            }
        };

        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        NavTreeItemViewModel selectedItem = CreateDepotFile("//depot/main/a.txt");

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), [selectedItem]);
        MenuItem item = FindMenuItem(flyout, "Checkout and Open");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastCheckoutPaths);
        Assert.Equal("12345", relay.LastCheckoutChangeId);
        Assert.Equal("//depot/main/a.txt", relay.LastOpenedDepotPath);
        Assert.True(selectedItem.IsCheckedOut);

        RefreshPlan applied = Assert.Single(relay.AppliedRefreshPlans);
        Assert.Contains("12345", applied.OpenedChanges);
    }

    [Fact]
    public async Task DepotNavigatorSubmit_UsesResolvedSinglePendingChange()
    {
        var relay = new FakeCommandRelay
        {
            ResolvedNavigatorSubmitChangeId = "12345"
        };
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateDepotFile("//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Submit...");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastNavigatorSubmitLookupPaths);
        Assert.Equal("12345", relay.LastSubmittedChangeId);
    }

    [Fact]
    public async Task DepotNavigatorRefreshSelection_AppliesNavRefreshPlan()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateDepotFile("//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Refresh Selection");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        RefreshPlan plan = Assert.Single(relay.AppliedRefreshPlans);
        Assert.Contains("//depot/main/a.txt", plan.NavDepotFiles);
    }

    [Fact]
    public async Task OpenedFilesMoveToAnotherChangelist_ReopensSelectedFilesToTarget()
    {
        var relay = new FakeCommandRelay
        {
            PickedPendingChangelist = "54321"
        };
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<OpenedFilesGridViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Move to Another Changelist...");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastReopenPaths);
        Assert.Equal("54321", relay.LastReopenTargetChangeId);
    }

    [Fact]
    public async Task OpenedFilesRevertIfUnchanged_DelegatesToRelay()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<OpenedFilesGridViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Revert If Unchanged");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastRevertUnchangedPaths);
    }

    [Fact]
    public async Task OpenedFilesSubmit_UsesCommonPendingChange()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false),
            CreatePendingFile("//depot/main/b.txt", "12345", isUnresolved: false)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<OpenedFilesGridViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Submit...");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("12345", relay.LastSubmittedChangeId);
    }

    [Fact]
    public async Task OpenedFilesSubmit_UsesSubmitOverrideLabelAndCommonPendingChange()
    {
        var relay = new FakeCommandRelay
        {
            SubmitOverrideTool = new ExternalToolDefinition
            {
                Id = "submit-tool",
                Name = "P4V Submit"
            }
        };
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<OpenedFilesGridViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Submit via P4V Submit...");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("12345", relay.LastSubmittedChangeId);
    }

    [Fact]
    public async Task WorkspaceNavigatorReconcile_UsesSelectedLocalPath()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath, "//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Reconcile...");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal([localPath], relay.LastReconcileDialogPaths);
    }

    [Fact]
    public async Task WorkspaceNavigatorOpen_UsesLocalPath()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath, "//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Open");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(localPath, relay.LastOpenedLocalPath);
    }

    [Fact]
    public async Task WorkspaceNavigatorShowInHistory_ResolvesDepotPath()
    {
        var relay = new FakeCommandRelay();
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");
        relay.DepotPathsByLocalPath[localPath] = "//depot/main/a.txt";
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Show in History");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt", relay.LastHistoryPath);
    }

    [Fact]
    public async Task WorkspaceNavigatorShowInRevisionGraph_ResolvesDepotPath()
    {
        var relay = new FakeCommandRelay();
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");
        relay.DepotPathsByLocalPath[localPath] = "//depot/main/a.txt";
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Show in Revision Graph");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt", relay.LastRevisionGraphPath);
    }

    [Fact]
    public async Task OpenedFilesShowInRevisionGraph_DelegatesToRelay()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<OpenedFilesGridViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Show in Revision Graph");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt", relay.LastRevisionGraphPath);
    }

    [Fact]
    public async Task WorkspaceNavigatorMarkForAdd_UsesSelectedLocalPath()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath, "//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Mark for Add");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal([localPath], relay.LastMarkForAddPaths);
    }

    [Fact]
    public async Task WorkspaceNavigatorMarkForDelete_UsesResolvedDepotPath()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath, "//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Mark for Delete");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastMarkForDeletePaths);
    }

    [Fact]
    public async Task WorkspaceNavigatorRemoveFromWorkspace_UsesResolvedDepotPath()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath, "//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Remove from Workspace");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastRemoveFromWorkspacePaths);
    }

    [Fact]
    public async Task WorkspaceNavigatorShowInSwarm_ResolvesDepotPath()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");

        var selected = new object[]
        {
            CreateWorkspaceFile(localPath, "//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Show in Swarm");

        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal("//depot/main/a.txt", relay.LastSwarmPath);
    }

    [Fact]
    public async Task DepotNavigatorTagWithLabel_DelegatesToRelay()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreateDepotFile("//depot/main/a.txt")
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<NavToolViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Tag with Label...");
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastTagDepotPaths);
        Assert.False(relay.LastTagWorkspaceRevisions);
    }

    [Fact]
    public async Task OpenedFilesTagWithLabel_UsesWorkspaceRevisionMode()
    {
        var relay = new FakeCommandRelay();
        var service = CreateService(relay, new FakeClipboardService(), new FakeNotificationService());

        var selected = new object[]
        {
            CreatePendingFile("//depot/main/a.txt", "12345", isUnresolved: false)
        };

        MenuFlyout flyout = service.BuildFor(CreateUninitialized<OpenedFilesGridViewModel>(), selected);
        MenuItem item = FindMenuItem(flyout, "Tag with Label...");
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(50);

        Assert.Equal(["//depot/main/a.txt"], relay.LastTagDepotPaths);
        Assert.True(relay.LastTagWorkspaceRevisions);
    }

    private static FileContextMenuService CreateService(
        FakeCommandRelay relay,
        FakeClipboardService clipboard,
        FakeNotificationService notifications)
    {
        return new FileContextMenuService(
            relay,
            new SelectionPathResolver(relay),
            clipboard,
            notifications,
            new FakeExternalToolService(),
            CreateUninitialized<ConnectionManager>(),
            new PassThroughContextMenuComposer());
    }

    private static PendingFileViewModel CreatePendingFile(string depotFile, string changeId, bool isUnresolved)
    {
        var viewModel = new PendingFileViewModel(new OpenedFileRecord
        {
            DepotFile = depotFile,
            Action = "edit",
            Rev = "1",
            Type = "text"
        }, changeId);

        viewModel.IsUnresolved = isUnresolved;
        return viewModel;
    }

    private static NavTreeItemViewModel CreateDepotFile(string depotPath)
    {
        var item = CreateUninitialized<NavTreeItemViewModel>();
        item.Path = depotPath;
        item.Name = Path.GetFileName(depotPath);
        item.IsDirectory = false;
        item.IsCheckedOut = false;
        return item;
    }

    private static WorkspacesTreeItemViewModel CreateWorkspaceFile(string localPath, string? depotPath = null)
    {
        string directoryPath = Path.GetDirectoryName(localPath)!;
        DirectoryInfo directoryInfo = new(directoryPath);
        if (!directoryInfo.Exists)
        {
            directoryInfo.Create();
        }

        FileInfo fileInfo = new(localPath);
        if (!fileInfo.Exists)
        {
            using FileStream stream = fileInfo.Create();
        }

        var viewModel = new WorkspacesTreeItemViewModel(
            fileInfo,
            new B4U.Perforce.PerforceService(new Serilog.LoggerConfiguration().CreateLogger()),
            directoryPath)
        {
            DepotPath = depotPath
        };

        return viewModel;
    }

    private static PendingFileViewModel CreateShelvedFile(string depotFile, string changeId, string rev)
    {
        return new PendingFileViewModel(new FilesFileRecord
        {
            DepotFile = depotFile,
            Action = "edit",
            Rev = rev,
            Type = "text"
        }, changeId, isShelved: true);
    }

    private static MenuItem FindMenuItem(MenuFlyout flyout, string header)
    {
        MenuItem? item = flyout.Items
            .OfType<MenuItem>()
            .FirstOrDefault(i => string.Equals(i.Header?.ToString(), header, StringComparison.Ordinal));

        return item ?? throw new InvalidOperationException($"Menu item '{header}' not found.");
    }

#pragma warning disable SYSLIB0050
    private static T CreateUninitialized<T>() where T : class =>
        (T)FormatterServices.GetUninitializedObject(typeof(T));
#pragma warning restore SYSLIB0050

    private sealed class FakeCommandRelay : IFileContextMenuCommandRelay, IPathResolutionService
    {
        public CommandResult ShelveResult { get; set; } = new() { Success = true, Refresh = new RefreshPlan() };
        public CommandResult CheckoutResult { get; set; } = new() { Success = true, Refresh = new RefreshPlan() };

        public List<IReadOnlyList<string>> ShelveFilesCalls { get; } = [];
        public List<(IReadOnlyList<string> DepotFiles, string? ChangeId)> ResolveCalls { get; } = [];
        public List<RefreshPlan> AppliedRefreshPlans { get; } = [];
        public List<DiffRequest> ShownDiffRequests { get; } = [];
        public string? LastWorkspaceDiffSpec { get; private set; }
        public (string LeftSpec, string RightSpec)? LastExplicitDiffSpecs { get; private set; }
        public string? LastShelvedHaveDepotFile { get; private set; }
        public string? LastShelvedHeadDepotFile { get; private set; }
        public string? LastOpenedLocalPath { get; private set; }
        public string? LastOpenedDepotPath { get; private set; }
        public string? LastHistoryPath { get; private set; }
        public string? LastRevisionGraphPath { get; private set; }
        public IReadOnlyList<string> LastReconcileDialogPaths { get; private set; } = [];
        public IReadOnlyList<string> LastCheckoutPaths { get; private set; } = [];
        public string? LastCheckoutChangeId { get; private set; }
        public IReadOnlyList<string> LastRevertUnchangedPaths { get; private set; } = [];
        public IReadOnlyList<string> LastReopenPaths { get; private set; } = [];
        public string? LastReopenTargetChangeId { get; private set; }
        public string? LastSubmittedChangeId { get; private set; }
        public ExternalToolDefinition? SubmitOverrideTool { get; set; }
        public IReadOnlyList<string> LastNavigatorSubmitLookupPaths { get; private set; } = [];
        public string? ResolvedNavigatorSubmitChangeId { get; set; }
        public string? PickedPendingChangelist { get; set; } = "12345";
        public IReadOnlyList<string> LastMarkForAddPaths { get; private set; } = [];
        public IReadOnlyList<string> LastMarkForDeletePaths { get; private set; } = [];
        public IReadOnlyList<string> LastRemoveFromWorkspacePaths { get; private set; } = [];
        public IReadOnlyList<string> LastSyncToHeadPaths { get; private set; } = [];
        public string? LastSwarmPath { get; private set; }
        public IReadOnlyList<string> LastTagDepotPaths { get; private set; } = [];
        public bool LastTagWorkspaceRevisions { get; private set; }
        public IReadOnlyList<string> LastTagRevisionSpecs { get; private set; } = [];
        public IReadOnlyList<DescribeFile> LastTagSubmittedFiles { get; private set; } = [];
        public string? LastTagSubmittedChangeId { get; private set; }
        public Dictionary<string, string> DepotPathsByLocalPath { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
        {
            ShelveFilesCalls.Add(depotFiles.ToArray());
            return Task.FromResult(ShelveResult);
        }

        public Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null) =>
            Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });

        public Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null)
        {
            LastCheckoutPaths = depotPaths.ToArray();
            LastCheckoutChangeId = changeId;
            return Task.FromResult(CheckoutResult);
        }

        public Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles) =>
            Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });

        public Task<CommandResult> RevertUnchangedFilesAsync(IReadOnlyList<string> depotFiles) =>
            Task.FromResult(new CommandResult
            {
                Success = true,
                Refresh = new RefreshPlan(),
                AffectedCount = (LastRevertUnchangedPaths = depotFiles.ToArray()).Count
            });

        public Task<CommandResult> ReopenFilesToChangeAsync(IReadOnlyList<string> depotFiles, string targetChangeId)
        {
            LastReopenPaths = depotFiles.ToArray();
            LastReopenTargetChangeId = targetChangeId;
            return Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });
        }

        public Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
            Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });

        public Task ApplyRefreshPlanAsync(RefreshPlan? plan)
        {
            if (plan != null)
            {
                AppliedRefreshPlans.Add(plan);
            }

            return Task.CompletedTask;
        }

        public string? GetSelectedPendingChangeId() => "12345";
        public Task<string?> PickPendingChangelistAsync(string title, string confirmText, string? preferredChangeId = null) =>
            Task.FromResult(PickedPendingChangelist);
        public ExternalToolDefinition? GetSubmitOverrideTool() => SubmitOverrideTool;
        public Task<CommandResult> SubmitPendingChangeAsync(string changeId)
        {
            LastSubmittedChangeId = changeId;
            return Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });
        }
        public Task<string?> TryGetSinglePendingNumberedChangelistForDepotPathsAsync(IReadOnlyList<string> depotPaths)
        {
            LastNavigatorSubmitLookupPaths = depotPaths.ToArray();
            return Task.FromResult(ResolvedNavigatorSubmitChangeId);
        }

        public Task OpenFileInEditorAsync(string depotFile, bool isLocal = false)
        {
            if (!isLocal)
            {
                LastOpenedDepotPath = depotFile;
            }

            return Task.CompletedTask;
        }
        public Task OpenLocalPathInEditorAsync(string localPath)
        {
            LastOpenedLocalPath = localPath;
            return Task.CompletedTask;
        }
        public Task OpenFolderInExplorerAsync(string localPath) => Task.CompletedTask;
        public Task ShowDiffRequestAsync(DiffRequest request)
        {
            ShownDiffRequests.Add(request);
            return Task.CompletedTask;
        }
        public Task ShowBlameAsync(B4U.Perforce.Models.BlameRequest request) => Task.CompletedTask;
        public Task OpenDiffRequestInNewTabAsync(DiffRequest request) => Task.CompletedTask;
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false)
        {
            LastExplicitDiffSpecs = (leftSpec, rightSpec);
            return Task.CompletedTask;
        }
        public Task DiffAgainstWorkspaceAsync(string depotRevisionSpec)
        {
            LastWorkspaceDiffSpec = depotRevisionSpec;
            return Task.CompletedTask;
        }
        public Task ShowInNavigatorAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInHistoryAsync(string depotFile)
        {
            LastHistoryPath = depotFile;
            return Task.CompletedTask;
        }
        public Task ShowInRevisionGraphAsync(string depotFile)
        {
            LastRevisionGraphPath = depotFile;
            return Task.CompletedTask;
        }
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false)
        {
            LastShelvedHaveDepotFile = depotFile;
            return Task.CompletedTask;
        }
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false)
        {
            LastShelvedHeadDepotFile = depotFile;
            return Task.CompletedTask;
        }

        public Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
        {
            ResolveCalls.Add((depotFiles.ToArray(), changeId));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotFiles) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths)
        {
            IReadOnlyList<string> results = localPaths
                .Where(DepotPathsByLocalPath.ContainsKey)
                .Select(path => DepotPathsByLocalPath[path])
                .ToList();
            return Task.FromResult(results);
        }
        public Task AddFileBookmarkAsync(string depotPath) => Task.CompletedTask;
        public Task AddFolderBookmarkAsync(string depotPath) => Task.CompletedTask;
        public Task AddChangelistBookmarkAsync(string changeNumber) => Task.CompletedTask;
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths) =>
            Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });
        public Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths)
        {
            LastSyncToHeadPaths = paths.ToArray();
            return Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });
        }
        public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths)
        {
            LastRemoveFromWorkspacePaths = depotPaths.ToArray();
            return Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });
        }
        public Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null)
        {
            LastMarkForAddPaths = localPaths.ToArray();
            return Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });
        }
        public Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null)
        {
            LastMarkForDeletePaths = depotPaths.ToArray();
            return Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan() });
        }
        public Task ShowInSwarmAsync(string depotPath)
        {
            LastSwarmPath = depotPath;
            return Task.CompletedTask;
        }
        public Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) =>
            Task.CompletedTask;
        public Task ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null)
        {
            LastReconcileDialogPaths = localPaths.ToArray();
            return Task.CompletedTask;
        }

        public Task ShowTagWithLabelForDepotPathsAsync(IReadOnlyList<string> depotPaths, bool workspaceRevisions)
        {
            LastTagDepotPaths = depotPaths.ToArray();
            LastTagWorkspaceRevisions = workspaceRevisions;
            return Task.CompletedTask;
        }

        public Task ShowTagWithLabelForRevisionSpecsAsync(IReadOnlyList<string> revisionSpecs)
        {
            LastTagRevisionSpecs = revisionSpecs.ToArray();
            return Task.CompletedTask;
        }

        public Task ShowTagWithLabelForSubmittedChangeAsync(string changeId)
        {
            LastTagSubmittedChangeId = changeId;
            return Task.CompletedTask;
        }

        public Task ShowTagWithLabelForSubmittedFilesAsync(IReadOnlyList<DescribeFile> files)
        {
            LastTagSubmittedFiles = files.ToArray();
            return Task.CompletedTask;
        }
    }

    private sealed class PassThroughContextMenuComposer : IContextMenuComposer
    {
        public void Apply(MenuFlyout flyout, object? contextDataContext, IReadOnlyList<object> selectedItems)
        {
        }
    }

    private sealed class FakeClipboardService : IClipboardService
    {
        public string? LastText { get; private set; }

        public Task<bool> SetTextAsync(string text)
        {
            LastText = text;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;

        public ReactiveUI.Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction { get; } = new();

        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }

    private sealed class FakeExternalToolService : IExternalToolService
    {
        public IReadOnlyList<ExternalToolDefinition> Tools { get; } = [];
        public IObservable<Unit> ToolsChanged { get; } = Observable.Never<Unit>();
        public bool HasSubmitOverride => false;
        public ExternalToolOverrideBehavior SubmitOverrideBehavior => ExternalToolOverrideBehavior.ReplaceNativeOperation;

        public IReadOnlyList<ExternalToolDefinition> GetToolsForContext(ExternalToolContext context) => [];
        public IReadOnlyList<ExternalToolDefinition> GetToolsMenuItems() => [];
        public Task<ExternalToolResult> ExecuteAsync(ExternalToolDefinition tool, ExternalToolExecutionContext context) =>
            Task.FromResult(ExternalToolResult.Succeeded());
        public void AddTool(ExternalToolDefinition tool) { }
        public void UpdateTool(ExternalToolDefinition tool) { }
        public void RemoveTool(string toolId) { }
        public void ReloadFromDisk() { }
        public void SaveToDisk() { }
        public string SubstituteVariables(string input, ExternalToolExecutionContext context) => input;
        public P4VImportResult ImportFromP4V(string path) => P4VImportResult.Succeeded([]);
        public string? GetDefaultP4VCustomToolsPath() => null;
        public ExternalToolDefinition? GetSubmitOverrideTool() => null;
        public void SetSubmitOverrideTool(string? toolId) { }
        public void SetSubmitOverrideBehavior(ExternalToolOverrideBehavior behavior) { }
        public Task<ExternalToolResult> ExecuteSubmitOverrideAsync(string changelistNumber, ExternalToolExecutionContext context) =>
            Task.FromResult(ExternalToolResult.Failed("Not configured"));
    }
}
