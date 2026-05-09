using B4U.Models.RevisionGraph;

namespace B4U.ViewModels.Tools;

public sealed class RevisionGraphNodeViewModel
{
    public RevisionGraphNodeViewModel(RevisionGraphNode node, string? previousRevisionSpec)
    {
        Node = node;
        PreviousRevisionSpec = previousRevisionSpec;
    }

    public RevisionGraphNode Node { get; }

    public string DepotFile => Node.DepotFile;

    public long Revision => Node.Revision;

    public long Change => Node.Change;

    public string Action => Node.Action;

    public string User => Node.User;

    public string FileType => Node.FileType;

    public string Description => Node.Description;

    public string RevisionSpec => $"{Node.DepotFile}#{Node.Revision}";

    public string? PreviousRevisionSpec { get; }

    public bool HasPreviousRevision => !string.IsNullOrWhiteSpace(PreviousRevisionSpec);

    public string SubmittedAtText => Node.SubmittedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm");

    public string DescriptionFirstLine
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Node.Description))
            {
                return string.Empty;
            }

            int newlineIndex = Node.Description.IndexOf('\n');
            return newlineIndex < 0 ? Node.Description : Node.Description[..newlineIndex];
        }
    }
}
