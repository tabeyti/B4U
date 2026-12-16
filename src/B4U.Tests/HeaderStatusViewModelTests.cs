using System.Text.Json;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.ViewModels;
using Serilog;

namespace B4U.Tests;

public sealed class HeaderStatusViewModelTests
{
    [Fact]
    public async Task QueryHeaderWorkspacesAsync_FiltersByCurrentPerforceUser()
    {
        var perforceService = new RecordingPerforceService
        {
            User = "alice"
        };

        IReadOnlyList<WorkspaceRecord> workspaces =
            await HeaderStatusViewModel.QueryHeaderWorkspacesAsync(perforceService);

        Assert.Empty(workspaces);
        Assert.Equal("clients", perforceService.Command);
        Assert.Equal(["-u", "alice"], perforceService.Arguments);
    }

    private sealed class RecordingPerforceService : PerforceService
    {
        public RecordingPerforceService()
            : base(new LoggerConfiguration().CreateLogger())
        {
        }

        public string Command { get; private set; } = string.Empty;
        public IReadOnlyList<string> Arguments { get; private set; } = [];

        public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(string command, params string[] args)
        {
            Command = command;
            Arguments = args;
            return Task.FromResult<IReadOnlyList<JsonElement>>([]);
        }
    }
}
