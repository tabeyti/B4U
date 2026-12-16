using Serilog;
using B4U.Perforce;
using System.Text.Json;

namespace B4U.Tests.Stubs;

/// <summary>
/// A stub PerforceService that returns null/empty for all commands.
/// Used in unit tests to avoid spawning real p4 processes.
/// Tests should use override hooks on ViewModels rather than relying on this stub's behavior.
/// </summary>
public sealed class StubPerforceService : PerforceService
{
    public StubPerforceService() : base(new LoggerConfiguration().CreateLogger())
    {
    }

    public override Task<string?> RunAsync(string command, params string[] args) => Task.FromResult<string?>(null);

    public override Task<string?> RunRawAsync(string command, params string[] args) => Task.FromResult<string?>(null);

    public override Task<string?> RunRawAsync(string command, IReadOnlyList<string> args, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);

    public override Task<string?> RunCliTextAsync(string command, params string[] args) => Task.FromResult<string?>(null);

    public override Task<string?> RunCliAsync(string command, params string[] args) => Task.FromResult<string?>(null);

    public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(string command, params string[] args) =>
        Task.FromResult<IReadOnlyList<JsonElement>>([]);

    public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(string command, IReadOnlyList<string> args, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<JsonElement>>([]);
}
