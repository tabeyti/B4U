using B4U.Perforce.Records;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools.Pending;

/// <summary>
/// Represents a file in the opened or shelved files grid.
/// Contains file metadata, action type, and status indicators.
/// </summary>
public partial class PendingFileViewModel : ViewModelBase
{
    [Reactive] private string _change = string.Empty;
    [Reactive] private string _action = string.Empty;
    [Reactive] private string _depotFile = string.Empty;
    [Reactive] private string _rev = string.Empty;
    [Reactive] private string _type = string.Empty;
    [Reactive] private bool _isShelved;
    [Reactive] private bool _isUnresolved;
    [Reactive] private string _clientFile = string.Empty;
    [Reactive] private string _localPath = string.Empty;
    [Reactive] private int _baseRevision;
    [Reactive] private int _headRevision;
    [Reactive] private bool _isOutOfDate;

    public string FileName => System.IO.Path.GetFileName(DepotFile);
    public string StableKey =>
        IsShelved && !string.IsNullOrWhiteSpace(Rev)
            ? $"{DepotFile}#{Rev}"
            : DepotFile;

    public PendingFileViewModel()
    {
    }

    public PendingFileViewModel(ChangeFileRecord file, string changeId = "")
    {
        Action = file.Action;
        DepotFile = file.DepotFile;
        Type = file.Type;
        Change = changeId;
        IsShelved = false;
    }

    public PendingFileViewModel(FilesFileRecord file, string changeId = "", bool isShelved = false)
    {
        Action = file.Action;
        DepotFile = file.DepotFile;
        Rev = file.Rev;
        Type = file.Type;
        Change = changeId;
        IsShelved = isShelved;
    }

    public PendingFileViewModel(OpenedFileRecord file, string changeId = "")
    {
        Action = file.Action;
        DepotFile = file.DepotFile;
        Rev = file.Rev;
        Type = file.Type;
        Change = string.IsNullOrEmpty(changeId) ? file.Change : changeId;
        IsShelved = false;
    }

    public void UpdateFrom(PendingFileViewModel source)
    {
        Change = source.Change;
        Action = source.Action;
        DepotFile = source.DepotFile;
        Rev = source.Rev;
        Type = source.Type;
        IsShelved = source.IsShelved;
        IsUnresolved = source.IsUnresolved;
        ClientFile = source.ClientFile;
        LocalPath = source.LocalPath;
        BaseRevision = source.BaseRevision;
        HeadRevision = source.HeadRevision;
        IsOutOfDate = source.IsOutOfDate;
    }
}
