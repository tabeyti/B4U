using Avalonia.Headless.XUnit;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using Serilog;

namespace B4U.Tests;

public sealed class CommandLogActiveSelectionTests
{
    [AvaloniaFact]
    public void SelectOldestActiveCommand_SelectsOldestAcrossPerforceAndSwarm()
    {
        DateTime now = DateTime.UtcNow;
        var perforce = new CommandLogEntry { StartedAtUtc = now.AddMinutes(-1), Status = "Running", CommandText = "p4 sync" };
        var swarm = new SwarmCommandLogEntry { StartedAtUtc = now.AddMinutes(-2), Status = "Running", HttpMethod = "GET", RequestPath = "reviews" };
        var viewModel = new CommandLogViewModel(
            new SilentLogger(),
            new CommandLogServiceStub([perforce]),
            new SwarmCommandLogServiceStub([swarm]),
            new ClipboardServiceStub());

        viewModel.SelectOldestActiveCommand();

        Assert.Equal(CommandLogMode.Swarm, viewModel.SelectedMode);
        Assert.Same(swarm, viewModel.SelectedSwarmEntry);
    }

    [AvaloniaFact]
    public void SelectOldestActiveCommand_ClearsFilterAndSelectsPerforceEntry()
    {
        var oldest = new CommandLogEntry { StartedAtUtc = DateTime.UtcNow.AddMinutes(-2), Status = "Running", CommandText = "p4 sync" };
        var newest = new CommandLogEntry { StartedAtUtc = DateTime.UtcNow.AddMinutes(-1), Status = "Running", CommandText = "p4 opened" };
        var viewModel = new CommandLogViewModel(
            new SilentLogger(),
            new CommandLogServiceStub([newest, oldest]),
            new SwarmCommandLogServiceStub([]),
            new ClipboardServiceStub())
        {
            TextFilter = "does-not-match"
        };

        viewModel.SelectOldestActiveCommand();

        Assert.Equal(string.Empty, viewModel.TextFilter);
        Assert.Equal(CommandLogMode.Perforce, viewModel.SelectedMode);
        Assert.Same(oldest, viewModel.SelectedEntry);
    }

    private sealed class SilentLogger : ILogger
    {
        public void Write(Serilog.Events.LogEvent logEvent) { }
    }

    private sealed class ClipboardServiceStub : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class CommandLogServiceStub(IReadOnlyList<CommandLogEntry> entries) : ICommandLogService
    {
        public event EventHandler? ActiveCommandsChanged { add { } remove { } }
        public event EventHandler<CommandLogEntry>? EntryAdded { add { } remove { } }
        public event EventHandler<CommandLogEntry>? EntryUpdated { add { } remove { } }
        public event EventHandler? Cleared { add { } remove { } }
        public IReadOnlyList<CommandLogEntry> GetEntriesSnapshot() => entries;
        public int ActiveCommandCount => entries.Count(static entry => entry.IsRunning);
        public void Clear() { }
        public bool RequestCancellation(Guid commandId) => false;
    }

    private sealed class SwarmCommandLogServiceStub(IReadOnlyList<SwarmCommandLogEntry> entries) : ISwarmCommandLogService
    {
        public event EventHandler? ActiveRequestsChanged { add { } remove { } }
        public event EventHandler<SwarmCommandLogEntry>? EntryAdded { add { } remove { } }
        public event EventHandler<SwarmCommandLogEntry>? EntryUpdated { add { } remove { } }
        public event EventHandler? Cleared { add { } remove { } }
        public IReadOnlyList<SwarmCommandLogEntry> GetEntriesSnapshot() => entries;
        public int ActiveRequestCount => entries.Count(static entry => entry.IsRunning);
        public void Clear() { }
        public Guid RecordRequestStart(string httpMethod, string requestPath, string serverUrl, string apiVersion) => Guid.NewGuid();
        public void RecordRequestComplete(Guid requestId, int? httpStatusCode, long durationMs, string? responseBody, string? errorMessage) { }
    }
}
