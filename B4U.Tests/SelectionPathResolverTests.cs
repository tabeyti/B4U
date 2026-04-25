using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace B4U.Tests;

public sealed class SelectionPathResolverTests
{
    [Fact]
    public void CollectDepotNavigatorPaths_NormalizesDirectoriesAndFiltersCheckedOutFiles()
    {
        SelectionPathResolver resolver = new(new FakeRelay());
        IReadOnlyList<NavTreeItemViewModel> selected =
        [
            CreateNavItem("//depot/main/src", isDirectory: true),
            CreateNavItem("//depot/main/a.txt", isDirectory: false, isCheckedOut: false),
            CreateNavItem("//depot/main/b.txt", isDirectory: false, isCheckedOut: true)
        ];

        IReadOnlyList<string> paths = resolver.CollectDepotNavigatorPaths(
            selected,
            recursiveDirectories: true,
            includeItem: item => item.IsDirectory || !item.IsCheckedOut);

        Assert.Equal(
        [
            "//depot/main/src/...",
            "//depot/main/a.txt"
        ], paths);
    }

    [Fact]
    public async Task ResolveWorkspaceDepotPathsAsync_UsesDepotPathAndMappedLocalFallback()
    {
        FakeRelay relay = new();
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");
        relay.DepotPathsByLocalPath[localPath] = "//depot/main/a.txt";
        SelectionPathResolver resolver = new(relay);

        IReadOnlyList<WorkspacesTreeItemViewModel> selected =
        [
            CreateWorkspaceFile(localPath),
            CreateWorkspaceFile(Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "b.txt"), "//depot/main/b.txt")
        ];

        IReadOnlyList<string> paths = await resolver.ResolveWorkspaceDepotPathsAsync(selected, recursiveDirectories: false);

        Assert.Equal(
        [
            "//depot/main/b.txt",
            "//depot/main/a.txt"
        ], paths);
    }

    [Fact]
    public void CollectWorkspaceLocalPaths_WhenRecursiveDirectoriesEnabled_AppendsEllipsisForDirectories()
    {
        SelectionPathResolver resolver = new(new FakeRelay());
        string directoryPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "dir");
        DirectoryInfo directoryInfo = new(directoryPath);
        if (!directoryInfo.Exists)
        {
            directoryInfo.Create();
        }

        WorkspacesTreeItemViewModel directoryItem = CreateWorkspaceDirectory(directoryPath);

        IReadOnlyList<string> paths = resolver.CollectWorkspaceLocalPaths(
            [directoryItem],
            recursiveDirectories: true,
            includeDirectories: true);

        Assert.Single(paths);
        Assert.EndsWith(Path.Combine("dir", "..."), paths[0], StringComparison.OrdinalIgnoreCase);
    }

#pragma warning disable SYSLIB0050
    private static T CreateUninitialized<T>() where T : class =>
        (T)FormatterServices.GetUninitializedObject(typeof(T));
#pragma warning restore SYSLIB0050

    private static NavTreeItemViewModel CreateNavItem(string path, bool isDirectory, bool isCheckedOut = false)
    {
        NavTreeItemViewModel item = CreateUninitialized<NavTreeItemViewModel>();
        item.Path = path;
        item.IsDirectory = isDirectory;
        item.IsCheckedOut = isCheckedOut;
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

        WorkspacesTreeItemViewModel viewModel = new(
            fileInfo,
            new B4U.Perforce.PerforceService(new Serilog.LoggerConfiguration().CreateLogger()),
            directoryPath)
        {
            DepotPath = depotPath
        };

        return viewModel;
    }

    private static WorkspacesTreeItemViewModel CreateWorkspaceDirectory(string localPath, string? depotPath = null)
    {
        DirectoryInfo directoryInfo = new(localPath);
        if (!directoryInfo.Exists)
        {
            directoryInfo.Create();
        }

        WorkspacesTreeItemViewModel viewModel = new(
            directoryInfo,
            new B4U.Perforce.PerforceService(new Serilog.LoggerConfiguration().CreateLogger()),
            directoryInfo.Parent?.FullName ?? directoryInfo.FullName)
        {
            DepotPath = depotPath
        };

        return viewModel;
    }

    private sealed class FakeRelay : IFileContextMenuCommandRelay
    {
        public Dictionary<string, string> DepotPathsByLocalPath { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) => throw new NotSupportedException();
        public Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null) => throw new NotSupportedException();
        public Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null) => throw new NotSupportedException();
        public Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles) => throw new NotSupportedException();
        public Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) => throw new NotSupportedException();
        public Task ApplyRefreshPlanAsync(RefreshPlan? plan) => throw new NotSupportedException();
        public string? GetSelectedPendingChangeId() => throw new NotSupportedException();
        public Task OpenFileInEditorAsync(string depotFile, bool isLocal = false) => throw new NotSupportedException();
        public Task OpenLocalPathInEditorAsync(string localPath) => throw new NotSupportedException();
        public Task ShowDiffRequestAsync(DiffRequest request) => throw new NotSupportedException();
        public Task ShowBlameAsync(B4U.Perforce.Models.BlameRequest request) => throw new NotSupportedException();
        public Task OpenDiffRequestInNewTabAsync(DiffRequest request) => throw new NotSupportedException();
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) => throw new NotSupportedException();
        public Task DiffAgainstWorkspaceAsync(string depotRevisionSpec) => throw new NotSupportedException();
        public Task ShowInNavigatorAsync(string depotFile) => throw new NotSupportedException();
        public Task ShowInHistoryAsync(string depotFile) => throw new NotSupportedException();
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => throw new NotSupportedException();
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => throw new NotSupportedException();
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) => throw new NotSupportedException();
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) => throw new NotSupportedException();
        public Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotFiles) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths)
        {
            IReadOnlyList<string> results = localPaths
                .Where(DepotPathsByLocalPath.ContainsKey)
                .Select(path => DepotPathsByLocalPath[path])
                .ToList();
            return Task.FromResult(results);
        }
        public Task AddFileBookmarkAsync(string depotPath) => throw new NotSupportedException();
        public Task AddFolderBookmarkAsync(string depotPath) => throw new NotSupportedException();
        public Task AddChangelistBookmarkAsync(string changeNumber) => throw new NotSupportedException();
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => throw new NotSupportedException();
        public Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths) => throw new NotSupportedException();
        public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) => throw new NotSupportedException();
        public Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null) => throw new NotSupportedException();
        public Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null) => throw new NotSupportedException();
        public Task ShowInSwarmAsync(string depotPath) => throw new NotSupportedException();
        public Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) => throw new NotSupportedException();
        public Task ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null) => throw new NotSupportedException();
    }
}
