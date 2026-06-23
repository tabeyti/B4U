using System.Collections.Generic;

namespace B4U.Perforce.Models;

/// <summary>
/// Transport used to execute the Perforce command.
/// </summary>
public enum PerforceCommandTransport
{
    NativeJson,
    NativeRaw,
    CliJson,
    CliText,
    NativeWithInput
}

/// <summary>
/// Telemetry payload emitted when a Perforce command starts.
/// </summary>
public sealed record PerforceCommandStartedTelemetry
{
    public Guid CommandId { get; init; }
    public DateTime StartedAtUtc { get; init; } = DateTime.UtcNow;
    public string CommandText { get; init; } = string.Empty;
    public string ConnectionKey { get; init; } = string.Empty;
    public string CommandGroupId { get; init; } = string.Empty;
    public string CommandGroupName { get; init; } = string.Empty;
    public PerforceCommandTransport Transport { get; init; }
    public bool IsCancellable { get; init; }
}

/// <summary>
/// Telemetry payload emitted when a Perforce command completes.
/// </summary>
public sealed record PerforceCommandTelemetry
{
    public Guid CommandId { get; init; }
    public DateTime StartedAtUtc { get; init; } = DateTime.UtcNow;
    public long DurationMs { get; init; }
    public string CommandText { get; init; } = string.Empty;
    public string ConnectionKey { get; init; } = string.Empty;
    public string CommandGroupId { get; init; } = string.Empty;
    public string CommandGroupName { get; init; } = string.Empty;
    public PerforceCommandTransport Transport { get; init; }
    public bool Success { get; init; }
    public bool WasCancelled { get; init; }
    public IReadOnlyList<string> WarningMessages { get; init; } = [];
    public string? Output { get; init; }
    public string? ErrorMessage { get; init; }
    public int? ExitCode { get; init; }
}
