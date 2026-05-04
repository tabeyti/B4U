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
        SelectionPathResolver resolver = new(new FakePathResolutionService());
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
        FakePathResolutionService pathResolutionService = new();
        string localPath = Path.Combine(Path.GetTempPath(), "B4U.Tests", Guid.NewGuid().ToString("N"), "a.txt");
        pathResolutionService.DepotPathsByLocalPath[localPath] = "//depot/main/a.txt";
        SelectionPathResolver resolver = new(pathResolutionService);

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
        SelectionPathResolver resolver = new(new FakePathResolutionService());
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

    private sealed class FakePathResolutionService : IPathResolutionService
    {
        public Dictionary<string, string> DepotPathsByLocalPath { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotFiles) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths)
        {
            IReadOnlyList<string> results = localPaths
                .Where(DepotPathsByLocalPath.ContainsKey)
                .Select(path => DepotPathsByLocalPath[path])
                .ToList();
            return Task.FromResult(results);
        }
    }
}
