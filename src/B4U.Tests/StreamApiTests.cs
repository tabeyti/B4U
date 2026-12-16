using System.Text.Json;
using System.Text.Json.Serialization;
using B4U.Perforce;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using Serilog;

namespace B4U.Tests;

public sealed class StreamApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly ILogger Logger = new LoggerConfiguration().CreateLogger();

    [Fact]
    public void StreamRecord_ParsesStreamsTaggedJson()
    {
        const string output = """
{"stream":"//Ace/main","parent":"none","type":"mainline","name":"Main","owner":"alice","options":"allsubmit unlocked toparent fromparent mergedown","update":"1710000000","access":"1710000300"}
{"stream":"//Ace/dev","parent":"//Ace/main","type":"development","name":"Dev","owner":"bob","parentView":"inherit"}
""";

        IReadOnlyList<StreamRecord> records = PerforceJsonRecordParser.ParseRecords<StreamRecord>(
            output,
            JsonOptions,
            Logger,
            nameof(StreamRecord_ParsesStreamsTaggedJson));

        Assert.Equal(2, records.Count);
        Assert.Equal("//Ace/main", records[0].Stream);
        Assert.Equal("none", records[0].Parent);
        Assert.Equal("mainline", records[0].Type);
        Assert.Equal("allsubmit unlocked toparent fromparent mergedown", records[0].Options);
        Assert.Equal("//Ace/main", records[1].Parent);
        Assert.Equal("inherit", records[1].ParentView);
    }

    [Fact]
    public void StreamViewMatchRecord_ParsesViewMatchTaggedJson()
    {
        const string output = """
{"stream":"//Ace/main","parent":"none","type":"mainline","name":"Main","owner":"alice","path":"//Ace/main/src/file.cs"}
""";

        IReadOnlyList<StreamViewMatchRecord> records = PerforceJsonRecordParser.ParseRecords<StreamViewMatchRecord>(
            output,
            JsonOptions,
            Logger,
            nameof(StreamViewMatchRecord_ParsesViewMatchTaggedJson));

        StreamViewMatchRecord record = Assert.Single(records);
        Assert.Equal("//Ace/main", record.Stream);
        Assert.Equal("//Ace/main/src/file.cs", record.Path);
    }

    [Fact]
    public void StreamSpecRecord_ParsesExtendedFieldsAndPreservesRawSpec()
    {
        const string raw = """
Stream: //Ace/dev
Owner: alice
Name: Dev
Parent: //Ace/main
Type: development
Update: 2026/05/27 11:20:00
Access: 2026/05/27 11:21:00
Options: allsubmit unlocked toparent fromparent mergedown
ParentView: inherit

Description:
	Development stream

Paths:
	share ...
	import tools/... //Tools/main/...

Remapped:
	tools/bin/... bin/...

Ignored:
	*.tmp

ChangeView:
	//Ace/dev/...@12345

Components:
	readonly //Lib/main lib

CustomField: keep-me
""";

        StreamSpecRecord spec = PerforceServiceExtensions.ParseStreamSpec(raw);

        Assert.Equal("//Ace/dev", spec.Stream);
        Assert.Equal("//Ace/main", spec.Parent);
        Assert.Equal("development", spec.Type);
        Assert.Equal("inherit", spec.ParentView);
        Assert.Contains("share ...", spec.PathsText, StringComparison.Ordinal);
        Assert.Contains("//Ace/dev/...@12345", spec.ChangeView, StringComparison.Ordinal);
        Assert.Contains("readonly //Lib/main lib", spec.ComponentsText, StringComparison.Ordinal);
        Assert.Equal(raw, spec.RawSpecText);

        string roundTrip = PerforceServiceExtensions.ToStreamSpecText(raw, spec);
        Assert.Contains("CustomField: keep-me", roundTrip, StringComparison.Ordinal);
    }

    [Fact]
    public void OpenedStreamSpecRecord_ParsesOpenedTaggedJson()
    {
        const string output = """
{"stream":"//Ace/dev","change":"123","client":"alice_ws","user":"alice","action":"edit","type":"stream"}
""";

        IReadOnlyList<OpenedStreamSpecRecord> records = PerforceJsonRecordParser.ParseRecords<OpenedStreamSpecRecord>(
            output,
            JsonOptions,
            Logger,
            nameof(OpenedStreamSpecRecord_ParsesOpenedTaggedJson));

        OpenedStreamSpecRecord record = Assert.Single(records);
        Assert.Equal("//Ace/dev", record.Stream);
        Assert.Equal("123", record.Change);
        Assert.Equal("edit", record.Action);
    }

    [Fact]
    public void StreamResolvePreviewRecord_ParsesResolvePreviewTaggedJson()
    {
        const string output = """
{"stream":"//Ace/dev","fromFile":"//Ace/main","startFromRev":"4","endFromRev":"5","baseFile":"//Ace/dev","baseRev":"3","resolveType":"content","how":"merge"}
""";

        IReadOnlyList<StreamResolvePreviewRecord> records = PerforceJsonRecordParser.ParseRecords<StreamResolvePreviewRecord>(
            output,
            JsonOptions,
            Logger,
            nameof(StreamResolvePreviewRecord_ParsesResolvePreviewTaggedJson));

        StreamResolvePreviewRecord record = Assert.Single(records);
        Assert.Equal("//Ace/main", record.FromFile);
        Assert.Equal("5", record.EndFromRev);
        Assert.Equal("merge", record.How);
    }

    [Fact]
    public void StreamHistoryRecord_ParsesStreamLogTaggedJson()
    {
        const string output = """
{"stream":"//Ace/dev","change":"42","action":"edit","time":"1710000000","user":"alice","client":"alice_ws","description":"Edit stream spec"}
""";

        IReadOnlyList<StreamHistoryRecord> records = PerforceJsonRecordParser.ParseRecords<StreamHistoryRecord>(
            output,
            JsonOptions,
            Logger,
            nameof(StreamHistoryRecord_ParsesStreamLogTaggedJson));

        StreamHistoryRecord record = Assert.Single(records);
        Assert.Equal("//Ace/dev", record.Stream);
        Assert.Equal("42", record.Change);
        Assert.Equal("Edit stream spec", record.Description);
    }

    [Fact]
    public void IstatRecord_ParsesAllDirectionTaggedJson()
    {
        const string output = """
{"stream":"//Ace/dev","parent":"//Ace/main","parentType":"mainline","toParentCopyStatus":"","fromParentMergeStatus":"","changeFlowsFromParent":"1"}
""";

        IstatRecord? record = PerforceJsonRecordParser.ParseSingle<IstatRecord>(
            output,
            JsonOptions,
            Logger,
            nameof(IstatRecord_ParsesAllDirectionTaggedJson));

        Assert.NotNull(record);
        Assert.True(record.CanCopyToParent);
        Assert.True(record.CanMergeFromParent);
        Assert.Equal("1", record.ChangeFlowsFromParent);
    }

    [Fact]
    public void BuildStreamsArgs_MapsQueryOptions()
    {
        var query = new StreamQuery
        {
            PathSpec = "//Ace/...",
            IncludeDeleted = true,
            IncludeUnloadedTaskStreams = true,
            MaxResults = 50,
            Fields = "Stream,Parent,Type",
            Filter = "Owner=alice"
        };

        IReadOnlyList<string> args = PerforceServiceExtensions.BuildStreamsArgs(query);

        Assert.Equal(
            ["-a", "-U", "-m", "50", "-T", "Stream,Parent,Type", "-F", "Owner=alice", "//Ace/..."],
            args);
    }

    [Fact]
    public async Task FindStreamsMatchingPathAsync_MapsViewMatchArguments()
    {
        var service = new CapturingPerforceService();

        await service.FindStreamsMatchingPathAsync(new FindInStreamsRequest
        {
            Files = ["//Ace/main/src/file.cs"],
            StreamPathSpecs = ["//Ace/..."],
            IncludeDeleted = true,
            IncludeUnloadedTaskStreams = true
        }, TestContext.Current.CancellationToken);

        Assert.Equal("streams", service.LastRecordsCommand);
        Assert.Equal(["--viewmatch", "-a", "-U", "//Ace/main/src/file.cs", "//Ace/..."], service.LastRecordsArgs);
    }

    [Fact]
    public async Task IstatAsync_MapsScopeAndDirectionArguments()
    {
        var service = new CapturingPerforceService();

        await service.IstatAsync(
            "//Ace/dev",
            StreamGraphHintScope.SpecOnly,
            allDirections: true,
            reverse: true,
            TestContext.Current.CancellationToken);

        Assert.Equal("istat", service.LastRecordsCommand);
        Assert.Equal(["-a", "-r", "-As", "//Ace/dev"], service.LastRecordsArgs);
    }

    [Fact]
    public async Task MergeStreamAsync_MapsPreviewScopeAndSourceArguments()
    {
        var service = new CapturingPerforceService();

        await service.MergeStreamAsync(new StreamMergeCopyRequest
        {
            Stream = "//Ace/dev",
            SourceStream = "//Ace/main",
            ChangeId = "123",
            Scope = StreamGraphHintScope.FilesOnly,
            Preview = true,
            Force = true
        }, TestContext.Current.CancellationToken);

        Assert.Equal("merge", service.LastRawCommand);
        Assert.Equal(["-n", "-F", "-c", "123", "-Af", "-S", "//Ace/dev", "--from", "//Ace/main"], service.LastRawArgs);
    }

    [Fact]
    public async Task SwitchStreamAsync_MapsOptionsAndChangeArgument()
    {
        var service = new CapturingPerforceService();

        await service.SwitchStreamAsync(new StreamSwitchRequest
        {
            Stream = "//Ace/dev",
            Change = "456",
            ReopenFiles = true,
            NoSync = true,
            AllowUnrelated = true,
            ResolveFlag = "-Rs"
        }, TestContext.Current.CancellationToken);

        Assert.Equal("switch", service.LastRawCommand);
        Assert.Equal(["-r", "--no-sync", "--allow-unrelated", "-Rs", "//Ace/dev@456"], service.LastRawArgs);
    }

    private sealed class CapturingPerforceService : PerforceService
    {
        public CapturingPerforceService() : base(StreamApiTests.Logger)
        {
        }

        public string? LastAsyncCommand { get; private set; }
        public string[] LastAsyncArgs { get; private set; } = [];
        public string? LastRawCommand { get; private set; }
        public string[] LastRawArgs { get; private set; } = [];
        public string? LastRecordsCommand { get; private set; }
        public string[] LastRecordsArgs { get; private set; } = [];

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            LastAsyncCommand = command;
            LastAsyncArgs = args;
            return Task.FromResult<string?>(string.Empty);
        }

        public override Task<IReadOnlyList<System.Text.Json.JsonElement>> RunRecordsAsync(string command, params string[] args)
        {
            LastRecordsCommand = command;
            LastRecordsArgs = args;
            return Task.FromResult<IReadOnlyList<System.Text.Json.JsonElement>>([]);
        }

        public override Task<string?> RunRawAsync(string command, params string[] args)
        {
            LastRawCommand = command;
            LastRawArgs = args;
            return Task.FromResult<string?>("ok");
        }
    }
}
