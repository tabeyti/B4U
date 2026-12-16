using Avalonia;
using System.Collections.Generic;
using B4U.Models.RevisionGraph;
using B4U.ViewModels;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

public sealed partial class RevisionGraphNodeViewModel : ViewModelBase
{
    public const double NodeWidth = 220;
    public const double NodeHeight = 96;

    public RevisionGraphNodeViewModel(RevisionGraphNode node, string? previousRevisionSpec)
    {
        Node = node;
        PreviousRevisionSpec = previousRevisionSpec;
        InputConnector = new RevisionGraphConnectorViewModel(this, RevisionGraphConnectorFlow.Input);
        OutputConnector = new RevisionGraphConnectorViewModel(this, RevisionGraphConnectorFlow.Output);
        Inputs = [InputConnector];
        Outputs = [OutputConnector];
    }

    public RevisionGraphNode Node { get; }

    [Reactive] private Point _location;
    [Reactive] private bool _isSelected;
    [Reactive] private double _opacity = 1d;
    [Reactive] private bool _isVisible = true;

    public RevisionGraphConnectorViewModel InputConnector { get; }
    public RevisionGraphConnectorViewModel OutputConnector { get; }
    public IReadOnlyList<RevisionGraphConnectorViewModel> Inputs { get; }
    public IReadOnlyList<RevisionGraphConnectorViewModel> Outputs { get; }

    public string DepotFile => Node.DepotFile;

    public string FileName => GetDepotFileName(Node.DepotFile);

    public string DirectoryPath => GetDepotDirectoryPath(Node.DepotFile);

    public long Revision => Node.Revision;

    public long Change => Node.Change;

    public string Action => Node.Action;

    public string User => Node.User;

    public string FileType => Node.FileType;

    public string Description => Node.Description;

    public string RevisionSpec => $"{Node.DepotFile}#{Node.Revision}";

    public string GraphNodeLabel => Revision.ToString();

    public string RevisionListTitle => Change > 0
        ? $"#{Revision} in CL {Change}"
        : $"#{Revision}";

    public string RevisionListMeta
    {
        get
        {
            string submittedAt = SubmittedAtText;
            if (string.IsNullOrWhiteSpace(User))
            {
                return $"{Action}  {submittedAt}";
            }

            return $"{Action} by {User}  {submittedAt}";
        }
    }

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

    private static string GetDepotFileName(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            return string.Empty;
        }

        int separatorIndex = depotFile.LastIndexOf('/');
        return separatorIndex >= 0 && separatorIndex + 1 < depotFile.Length
            ? depotFile[(separatorIndex + 1)..]
            : depotFile;
    }

    private static string GetDepotDirectoryPath(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            return string.Empty;
        }

        int separatorIndex = depotFile.LastIndexOf('/');
        return separatorIndex > 0
            ? depotFile[..separatorIndex]
            : string.Empty;
    }

}
