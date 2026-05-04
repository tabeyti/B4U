namespace B4U.Seeding.Models;

public sealed class SeedReport
{
    public string Verb { get; set; } = string.Empty;
    public string NamespaceId { get; set; } = string.Empty;
    public bool Success { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CompletedAtUtc { get; set; }
    public string ReportPath { get; set; } = string.Empty;
    public string ManifestPath { get; set; } = string.Empty;
    public List<SeedMetric> Metrics { get; set; } = [];
    public List<SeedCheckResult> Checks { get; set; } = [];
    public List<SeedIssue> Issues { get; set; } = [];

    public string ToHumanText()
    {
        var lines = new List<string>
        {
            $"{Verb} report for namespace '{NamespaceId}'",
            $"Success: {Success}",
            $"Started: {StartedAtUtc:O}",
            $"Completed: {CompletedAtUtc:O}"
        };

        if (!string.IsNullOrWhiteSpace(ReportPath))
        {
            lines.Add($"JSON report: {ReportPath}");
        }

        if (!string.IsNullOrWhiteSpace(ManifestPath))
        {
            lines.Add($"Manifest: {ManifestPath}");
        }

        foreach (SeedMetric metric in Metrics)
        {
            lines.Add($"{metric.Name}: {metric.Value}");
        }

        foreach (SeedCheckResult check in Checks)
        {
            lines.Add($"{(check.Success ? "[OK]" : "[FAIL]")} {check.Name}: {check.Details}");
        }

        foreach (SeedIssue issue in Issues)
        {
            lines.Add($"{issue.Severity}: {issue.Message}");
        }

        return string.Join(Environment.NewLine, lines);
    }
}

public sealed class SeedMetric
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class SeedCheckResult
{
    public string Name { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string Details { get; set; } = string.Empty;
}

public sealed class SeedIssue
{
    public string Severity { get; set; } = "info";
    public string Message { get; set; } = string.Empty;
}
