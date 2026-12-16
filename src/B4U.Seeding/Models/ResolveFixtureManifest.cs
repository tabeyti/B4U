namespace B4U.Seeding.Models;

internal sealed class ResolveFixtureManifest
{
    public string DepotName { get; set; } = string.Empty;
    public string MainClient { get; set; } = string.Empty;
    public string ConflictClient { get; set; } = string.Empty;
    public string FunctionalAdminUser { get; set; } = string.Empty;
    public string FunctionalAdminClient { get; set; } = string.Empty;
    public string FunctionalAdminPassword { get; set; } = string.Empty;
    public string MainRoot { get; set; } = string.Empty;
    public string ConflictRoot { get; set; } = string.Empty;
    public string DepotFile { get; set; } = string.Empty;
    public string ConflictLocalPath { get; set; } = string.Empty;
    public List<ResolveFixtureFile> Files { get; set; } = [];
    public string ConflictChangeId { get; set; } = string.Empty;
    public string BaseChangeId { get; set; } = string.Empty;
    public string TheirsChangeId { get; set; } = string.Empty;
}

internal sealed class ResolveFixtureFile
{
    public string RelativePath { get; set; } = string.Empty;
    public string DepotFile { get; set; } = string.Empty;
    public string MainLocalPath { get; set; } = string.Empty;
    public string ConflictLocalPath { get; set; } = string.Empty;
    public string BaseContent { get; set; } = string.Empty;
    public string YoursContent { get; set; } = string.Empty;
    public string TheirsContent { get; set; } = string.Empty;
}
