using System.Text.Json;
using B4U.Perforce;
using B4U.Services;
using Xunit;

namespace B4U.Tests;

public sealed class NavPathSyncServiceTests
{
    [Fact]
    public async Task SyncDepotToWorkspaceSelectionAsync_UsesDirectWhereMappingForFile()
    {
        var perforceService = new MappingPerforceService(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["//depot/main/file.txt"] = @"C:\workspace\main\file.txt"
            });
        var service = new NavPathSyncService(Serilog.Log.Logger, perforceService);

        string? navigatedPath = null;
        await service.SyncDepotToWorkspaceSelectionAsync(
            "//depot/main/file.txt",
            path =>
            {
                navigatedPath = path;
                return Task.CompletedTask;
            });

        Assert.Equal(@"C:\workspace\main\file.txt", navigatedPath);
        string commandPath = Assert.Single(perforceService.WhereCommandPaths);
        Assert.Equal("//depot/main/file.txt", commandPath);
    }

    [Fact]
    public async Task SyncDepotToWorkspaceSelectionAsync_FallsBackToRecursiveWhereForDirectory()
    {
        var perforceService = new MappingPerforceService(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["//depot/main/folder/..."] = @"C:\workspace\main\folder\..."
            });
        var service = new NavPathSyncService(Serilog.Log.Logger, perforceService);

        string? navigatedPath = null;
        await service.SyncDepotToWorkspaceSelectionAsync(
            "//depot/main/folder",
            path =>
            {
                navigatedPath = path;
                return Task.CompletedTask;
            });

        Assert.Equal(@"C:\workspace\main\folder", navigatedPath);
        Assert.Equal(
            ["//depot/main/folder", "//depot/main/folder/..."],
            perforceService.WhereCommandPaths);
    }

    private sealed class MappingPerforceService : PerforceService
    {
        private readonly IReadOnlyDictionary<string, string> _localPathByDepotPath;

        public MappingPerforceService(IReadOnlyDictionary<string, string> localPathByDepotPath)
            : base(Serilog.Log.Logger)
        {
            _localPathByDepotPath = localPathByDepotPath;
        }

        public List<string> WhereCommandPaths { get; } = [];

        public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(string command, params string[] args)
        {
            if (!string.Equals(command, "where", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult<IReadOnlyList<JsonElement>>([]);
            }

            var results = new List<JsonElement>();
            foreach (string arg in args)
            {
                WhereCommandPaths.Add(arg);
                if (!_localPathByDepotPath.TryGetValue(arg, out string? localPath))
                {
                    continue;
                }

                results.Add(JsonSerializer.SerializeToElement(new
                {
                    DepotFile = arg,
                    ClientFile = $"//client/{arg.TrimStart('/')}",
                    Path = localPath
                }));
            }

            return Task.FromResult<IReadOnlyList<JsonElement>>(results);
        }
    }
}
