using System;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

public partial class FileHistoryRowViewModel : ViewModelBase
{
    [Reactive] private long _revision;
    [Reactive] private long _change;
    [Reactive] private DateTime _dateTime;
    [Reactive] private string _user = string.Empty;
    [Reactive] private string _action = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private string _depotFile = string.Empty;

    public FileHistoryRowViewModel(
        string depotFile,
        long revision,
        long change,
        long unixTime,
        string user,
        string action,
        string description)
    {
        UpdateFrom(depotFile, revision, change, unixTime, user, action, description);
    }

    public void UpdateFrom(
        string depotFile,
        long revision,
        long change,
        long unixTime,
        string user,
        string action,
        string description)
    {
        DepotFile = depotFile;
        Revision = revision;
        Change = change;
        DateTime = DateTimeOffset.FromUnixTimeSeconds(unixTime).LocalDateTime;
        User = user;
        Action = action;
        Description = description;
    }

    public string RevisionSpec => $"{DepotFile}#{Revision}";
}
