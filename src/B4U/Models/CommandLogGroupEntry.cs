using System;
using System.Collections.Generic;
using System.Text;

namespace B4U.Models;

/// <summary>
/// Represents a logical user action containing one or more Perforce commands.
/// </summary>
public sealed record CommandLogGroupEntry
{
    public string Id { get; init; } = string.Empty;
    public DateTime StartedAtUtc { get; init; } = DateTime.UtcNow;
    public string Name { get; init; } = string.Empty;
    public string Status { get; init; } = "Success";
    public string ConnectionKey { get; init; } = string.Empty;
    public int CommandCount { get; init; }
    public string CommandCountText => CommandCount.ToString();
    public int RunningCount { get; init; }
    public long DurationMs { get; init; }
    public IReadOnlyList<CommandLogEntry> Commands { get; init; } = [];

    /// <summary>
    /// Returns true if any command in this group is still running.
    /// </summary>
    public bool IsRunning => RunningCount > 0;

    /// <summary>
    /// Gets the current elapsed time in milliseconds.
    /// </summary>
    public long CurrentElapsedMs => IsRunning
        ? (long)(DateTime.UtcNow - StartedAtUtc).TotalMilliseconds
        : DurationMs;

    /// <summary>
    /// Builds a readable detail summary for the grouped commands.
    /// </summary>
    public string DetailText
    {
        get
        {
            var builder = new StringBuilder();
            builder.AppendLine(Name);
            builder.AppendLine($"GroupId: {Id}");
            builder.AppendLine($"Status: {Status}");
            builder.AppendLine($"Duration: {CurrentElapsedMs} ms");
            builder.AppendLine($"Connection: {ConnectionKey}");
            builder.AppendLine($"Commands: {CommandCount}");
            builder.AppendLine();

            foreach (CommandLogEntry command in Commands)
            {
                builder.Append(command.StartedAtUtc.ToLocalTime().ToString("HH:mm:ss.fff"));
                builder.Append(' ');
                builder.Append(command.Status);
                builder.Append(' ');
                builder.AppendLine(command.CommandText);
            }

            return builder.ToString();
        }
    }
}
