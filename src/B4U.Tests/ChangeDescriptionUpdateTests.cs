using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using Serilog;

namespace B4U.Tests;

public sealed class ChangeDescriptionUpdateTests
{
    private const string OriginalSpec = """
Change: 534

Client: test-client

User: test-user

Status: pending

Description:
	old description

Jobs:
	job-123 # fix

Files:
	//depot/main/file.txt#1 edit
""";

    [Fact]
    public async Task UpdateChangeDescriptionAsync_PreservesSpecAndVerifiesCompleteMultilineValue()
    {
        const string description = "Heading\r\n\r\n\tindented code\r\nUnicode: café 🚀";
        string verifiedSpec = PerforceFormUtilities.ReplaceMultilineField(OriginalSpec, "Description", description);
        var service = new RecordingPerforceService(OriginalSpec, verifiedSpec);

        await service.UpdateChangeDescriptionAsync("534", description);

        Assert.Equal("change", service.InputCommand);
        Assert.Equal(["-i"], service.InputArgs);
        Assert.DoesNotContain("-f", service.InputArgs);
        Assert.Equal(
            "Heading\n\n\tindented code\nUnicode: café 🚀",
            PerforceFormUtilities.ReadMultilineField(service.ProvidedInput, "Description")
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .TrimEnd('\n'));
        Assert.Contains("Jobs:", service.ProvidedInput, StringComparison.Ordinal);
        Assert.Contains("Files:", service.ProvidedInput, StringComparison.Ordinal);
        Assert.Equal(2, service.RawRequestCount);
    }

    [Fact]
    public async Task UpdateChangeDescriptionAsync_ThrowsWhenNativeCommandFails()
    {
        var service = new RecordingPerforceService(OriginalSpec)
        {
            InputResult = new PerforceCommandResult
            {
                Success = false,
                ErrorOutput = "Change 534 belongs to another user."
            }
        };

        PerforceException exception = await Assert.ThrowsAsync<PerforceException>(
            () => service.UpdateChangeDescriptionAsync("534", "new description"));

        Assert.Contains("another user", exception.Message, StringComparison.Ordinal);
        Assert.Equal(1, service.RawRequestCount);
    }

    [Fact]
    public async Task UpdateChangeDescriptionAsync_ThrowsWhenReadBackIsIncomplete()
    {
        string incompleteSpec = PerforceFormUtilities.ReplaceMultilineField(OriginalSpec, "Description", "first line");
        var service = new RecordingPerforceService(OriginalSpec, incompleteSpec);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdateChangeDescriptionAsync("534", "first line\nsecond line"));

        Assert.Contains("did not store the complete description", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateChangeDescriptionAsync_RejectsEmbeddedNullBeforeSending()
    {
        var service = new RecordingPerforceService(OriginalSpec);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.UpdateChangeDescriptionAsync("534", "before\0after"));

        Assert.Equal(0, service.RawRequestCount);
        Assert.Null(service.InputCommand);
    }

    private sealed class RecordingPerforceService : PerforceService
    {
        private readonly Queue<string?> _rawResponses;

        public RecordingPerforceService(params string?[] rawResponses)
            : base(new LoggerConfiguration().CreateLogger())
        {
            Port = "ssl:perforce.example:1666";
            User = "test-user";
            Client = "test-client";
            _rawResponses = new Queue<string?>(rawResponses);
        }

        public PerforceCommandResult InputResult { get; set; } = new();
        public int RawRequestCount { get; private set; }
        public string? InputCommand { get; private set; }
        public IReadOnlyList<string> InputArgs { get; private set; } = [];
        public string ProvidedInput { get; private set; } = string.Empty;

        public override Task<string?> RunRawAsync(
            string command,
            IReadOnlyList<string> args,
            CancellationToken cancellationToken)
        {
            RawRequestCount++;
            return Task.FromResult(_rawResponses.Count > 0 ? _rawResponses.Dequeue() : null);
        }

        public override Task<PerforceCommandResult> RunWithInputDetailedAsync(
            string command,
            string[] args,
            Func<string> inputProvider,
            CancellationToken cancellationToken = default)
        {
            InputCommand = command;
            InputArgs = args;
            ProvidedInput = inputProvider();
            return Task.FromResult(InputResult);
        }
    }
}
