namespace B4U.Seeding.Models;

public sealed class VerificationSnapshot
{
    public bool StreamDepotExists { get; set; }
    public bool LegacyDepotExists { get; set; }
    public int StreamFileCount { get; set; }
    public int LegacyFileCount { get; set; }
    public int ReplayChangeCount { get; set; }
    public int DistinctSubmitterCount { get; set; }
    public int WorkspaceCount { get; set; }
    public int UserCount { get; set; }
    public int StreamCount { get; set; }
    public bool StreamTopologyPresent { get; set; }
    public int StreamScenarioChangeCount { get; set; }
    public bool StreamFocusFileExists { get; set; }
    public bool LegacyFocusFileExists { get; set; }
    public bool MergePathsResolvable { get; set; }
}
