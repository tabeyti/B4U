using B4U.Perforce.Records;

namespace B4U.Perforce.Models;

public enum PerforceIssueSeverity
{
    Info,
    Warning,
    Error
}

public sealed record PerforceIssue(string? Target, string Message, PerforceIssueSeverity Severity);

public sealed class DeleteChangesOutcome
{
    public List<string> DeletedChangeIds { get; } = [];

    public List<PerforceIssue> Issues { get; } = [];

    public bool HasErrors => Issues.Any(issue => issue.Severity == PerforceIssueSeverity.Error);
}

public sealed class CreatePendingChangeOutcome
{
    public string? ChangeId { get; set; }

    public List<PerforceIssue> Issues { get; } = [];

    public bool HasErrors => Issues.Any(issue => issue.Severity == PerforceIssueSeverity.Error);
}

public sealed class DeleteShelvedFilesOutcome
{
    public List<ShelveRecord> DeletedFiles { get; } = [];

    public List<PerforceIssue> Issues { get; } = [];

    public bool HasErrors => Issues.Any(issue => issue.Severity == PerforceIssueSeverity.Error);
}

public sealed class ShelveFilesOutcome
{
    public List<ShelveRecord> ShelvedFiles { get; } = [];

    public List<PerforceIssue> Issues { get; } = [];

    public bool HasErrors => Issues.Any(issue => issue.Severity == PerforceIssueSeverity.Error);
}
