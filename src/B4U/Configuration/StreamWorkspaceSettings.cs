namespace B4U.Configuration;

public enum WorkInStreamBehavior
{
    Ask = 0,
    UseDifferentWorkspace = 1,
    ReuseCurrentWorkspace = 2
}

public sealed class StreamWorkspaceSettings
{
    public WorkInStreamBehavior WorkInStreamBehavior { get; set; } = WorkInStreamBehavior.Ask;
    public bool NoSyncOnSwitch { get; set; }
    public bool AllowUnrelatedOnSwitch { get; set; }
}
