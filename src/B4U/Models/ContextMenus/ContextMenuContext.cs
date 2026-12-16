namespace B4U.Models.ContextMenus;

public enum ContextMenuContext
{
    Unknown = 0,
    NavigatorDepot,
    NavigatorWorkspace,
    PendingOpenedFile,
    PendingShelvedFile,
    PendingChangelist,
    HistoryChangelist,
    HistoryFileRevision,
    SubmittedChangeFile,
    LabelFile,
    WorkspaceRow,
    StreamRow
}

public enum ContextMenuCommandImportance
{
    Core = 0,
    Useful = 1,
    Niche = 2,
    BloatCompat = 3
}

public sealed class ContextMenuCommandDescriptor
{
    public required string Id { get; init; }

    public required ContextMenuContext Context { get; init; }

    public required string Header { get; init; }

    public string Description { get; init; } = string.Empty;

    public ContextMenuCommandImportance Importance { get; init; } = ContextMenuCommandImportance.Useful;

    public bool DefaultVisible { get; init; } = true;
}
