using B4U.Perforce;
using B4U.Perforce.Records;
using Serilog;

namespace B4U.Tests;

public sealed class LabelCommandArgsTests
{
    [Fact]
    public async Task LabelsAsync_BuildsExpectedArguments()
    {
        var svc = new RecordingPerforceService();
        svc.RunAsyncResponse = """
{"label":"rel-A","owner":"alice","description":"d","access":1,"update":2}
""";

        _ = await svc.LabelsAsync(new LabelQuery
        {
            CurrentUserOnly = true,
            User = "alice",
            NameFilter = "rel-*",
            NameFilterCaseInsensitive = "REL-*",
            MaxResults = 25,
            IncludeAllServers = true,
            ServerId = "edge-01",
            IncludeUnloaded = true,
            IncludeAutoreload = true,
            FileSpec = "//depot/main/..."
        });

        Assert.Equal("labels", svc.LastRunAsyncCommand);
        Assert.Equal(
            ["-t", "--me", "-u", "alice", "-e", "rel-*", "-E", "REL-*", "-m", "25", "-a", "-s", "edge-01", "-U", "-R", "//depot/main/..."],
            svc.LastRunAsyncArgs);
    }

    [Fact]
    public async Task SaveLabelSpecAsync_BuildsInputAndFlags()
    {
        var svc = new RecordingPerforceService
        {
            RunRawAsyncResponse = """
Label: rel-A
Owner: old-owner
Description:
	old
Options: unlocked noautoreload
Revision:
ServerID:
View:
	//depot/main/...
""",
            RunCliTextWithInputAsyncResponse = "Label rel-A saved."
        };

        var result = await svc.SaveLabelSpecAsync(
            new LabelSpecRecord
            {
                Label = "rel-A",
                Owner = "new-owner",
                Description = "new-desc",
                Options = "locked autoreload",
                Revision = "@100",
                ServerId = "commit",
                ViewText = "//depot/release/..."
            },
            new LabelSaveOptions
            {
                Force = true,
                Global = true
            });

        Assert.True(result.Success);
        Assert.Equal("label", svc.LastRunCliTextWithInputCommand);
        Assert.Equal(["-f", "-g", "-i"], svc.LastRunCliTextWithInputArgs);
        Assert.Contains("Owner: new-owner", svc.LastProvidedInput, StringComparison.Ordinal);
        Assert.Contains("Revision: @100", svc.LastProvidedInput, StringComparison.Ordinal);
        Assert.Contains("\t//depot/release/...", svc.LastProvidedInput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DeleteLabelAsync_BuildsExpectedArguments()
    {
        var svc = new RecordingPerforceService
        {
            RunRawAsyncResponse = "Label rel-A deleted."
        };

        LabelOperationResult result = await svc.DeleteLabelAsync("rel-A", force: true, global: true);

        Assert.True(result.Success);
        Assert.Equal("label", svc.LastRunRawAsyncCommand);
        Assert.Equal(["-f", "-g", "-d", "rel-A"], svc.LastRunRawAsyncArgs);
    }

    [Fact]
    public async Task LabelFilesAsync_UsesAtLabelSpecAndParsesOutput()
    {
        var svc = new RecordingPerforceService
        {
            RunRawAsyncResponse = """
//depot/main/a.txt#7 - edit change 1234 (text)
//depot/main/b.cs#2 - add change 1240 (text+C)
"""
        };

        IReadOnlyList<FilesFileRecord> files = await svc.LabelFilesAsync("rel-A", maxFiles: 50);

        Assert.Equal("files", svc.LastRunRawAsyncCommand);
        Assert.Equal(["-m", "50", "@rel-A"], svc.LastRunRawAsyncArgs);
        Assert.Equal(2, files.Count);
        Assert.Equal("//depot/main/a.txt", files[0].DepotFile);
        Assert.Equal("7", files[0].Rev);
    }

    [Fact]
    public async Task TagFilesWithLabelAsync_BuildsDryRunArguments()
    {
        var svc = new RecordingPerforceService
        {
            RunRawAsyncResponse = "preview ok"
        };

        _ = await svc.TagFilesWithLabelAsync(
            "rel-A",
            ["//depot/main/a.txt#3"],
            new LabelTagOptions
            {
                Remove = true,
                Global = true,
                PreviewOnly = true,
                Unloaded = true
            });

        Assert.Equal("tag", svc.LastRunRawAsyncCommand);
        Assert.Equal(["-d", "-g", "-n", "-U", "-l", "rel-A", "//depot/main/a.txt#3"], svc.LastRunRawAsyncArgs);
    }

    [Fact]
    public async Task SyncLabelFromWorkspaceAsync_BuildsDryRunArguments()
    {
        var svc = new RecordingPerforceService
        {
            RunRawAsyncResponse = "preview ok"
        };

        _ = await svc.SyncLabelFromWorkspaceAsync(
            "rel-A",
            ["//depot/main/..."],
            new LabelSyncOptions
            {
                Add = true,
                Delete = true,
                Global = true,
                PreviewOnly = true,
                Quiet = true
            });

        Assert.Equal("labelsync", svc.LastRunRawAsyncCommand);
        Assert.Equal(["-a", "-d", "-g", "-n", "-q", "-l", "rel-A", "//depot/main/..."], svc.LastRunRawAsyncArgs);
    }

    private sealed class RecordingPerforceService : PerforceService
    {
        public RecordingPerforceService()
            : base(new LoggerConfiguration().CreateLogger())
        {
        }

        public string? RunAsyncResponse { get; set; }
        public string? RunRawAsyncResponse { get; set; }
        public string? RunCliTextWithInputAsyncResponse { get; set; }
        public string LastRunAsyncCommand { get; private set; } = string.Empty;
        public string LastRunRawAsyncCommand { get; private set; } = string.Empty;
        public string LastRunCliTextWithInputCommand { get; private set; } = string.Empty;
        public IReadOnlyList<string> LastRunAsyncArgs { get; private set; } = [];
        public IReadOnlyList<string> LastRunRawAsyncArgs { get; private set; } = [];
        public IReadOnlyList<string> LastRunCliTextWithInputArgs { get; private set; } = [];
        public string LastProvidedInput { get; private set; } = string.Empty;

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            LastRunAsyncCommand = command;
            LastRunAsyncArgs = args;
            return Task.FromResult(RunAsyncResponse);
        }

        public override Task<string?> RunRawAsync(string command, params string[] args)
        {
            LastRunRawAsyncCommand = command;
            LastRunRawAsyncArgs = args;
            return Task.FromResult(RunRawAsyncResponse);
        }

        public override Task<string?> RunCliTextWithInputAsync(string command, string[] args, Func<string> inputProvider)
        {
            LastRunCliTextWithInputCommand = command;
            LastRunCliTextWithInputArgs = args;
            LastProvidedInput = inputProvider();
            return Task.FromResult(RunCliTextWithInputAsyncResponse);
        }
    }
}
