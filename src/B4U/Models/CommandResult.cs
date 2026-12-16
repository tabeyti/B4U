using System;

namespace B4U.Models;

public record CommandResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public Exception? Exception { get; set; }
    public string? RawOutput { get; set; }

    // Optional: context for follow-up refresh and logging
    public RefreshPlan? Refresh { get; set; }
    public int AffectedCount { get; set; }
    public string? SourceChangeId { get; set; }
    public string? TargetChangeId { get; set; }
}
