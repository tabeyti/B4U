using B4U.Perforce.Native;

namespace B4U.Perforce.Models;

internal enum PerforceCommandOutputMode
{
    TaggedJson,
    RawText
}

internal enum PerforceCommandProgressMode
{
    None,
    Progress,
    DirectCallback
}

internal sealed record PerforceConnectionSettings
{
    public required string Port { get; init; }
    public required string User { get; init; }
    public required string Client { get; init; }
    public string? Password { get; init; }
}

internal sealed record PerforceCommandRequest
{
    public Guid CommandId { get; init; } = Guid.NewGuid();
    public required string Command { get; init; }
    public IReadOnlyList<string> Args { get; init; } = [];
    public required PerforceConnectionSettings Connection { get; init; }
    public string CommandGroupId { get; set; } = string.Empty;
    public string CommandGroupName { get; set; } = string.Empty;
    public required PerforceCommandTransport Transport { get; init; }
    public PerforceCommandOutputMode OutputMode { get; init; } = PerforceCommandOutputMode.TaggedJson;
    public PerforceCommandProgressMode ProgressMode { get; init; } = PerforceCommandProgressMode.None;
    public IProgress<PerforceProgressUpdate>? Progress { get; init; }
    public Action<PerforceProgressUpdate>? DirectProgressCallback { get; init; }
    public Action<System.Text.Json.JsonElement>? DirectOutputCallback { get; init; }
    public Func<string>? InputProvider { get; init; }
    public bool IsCancellable { get; init; }
    public bool CollectOutput { get; init; } = true;
    public bool UseJsonElementsPreview { get; init; }
    public bool CaptureOutputPreview { get; init; } = true;
    public int MaxAuthRetries { get; init; }
    public Func<Task<bool>>? AuthenticateAsync { get; init; }
}
