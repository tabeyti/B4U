using System;
using B4U.Perforce.Records;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

public partial class HistoryTreeRowViewModel : ViewModelBase
{
    [Reactive] private string _change = string.Empty;
    [Reactive] private string _user = string.Empty;
    [Reactive] private DateTime _dateTime;
    [Reactive] private string _description = string.Empty;
    [Reactive] private ChangeRecord _changeRecord = new();

    public HistoryTreeRowViewModel(ChangeRecord record)
    {
        UpdateFrom(record);
    }

    public void UpdateFrom(ChangeRecord record)
    {
        ChangeRecord = record;
        Change = record.Change;
        User = record.User;
        Description = record.Desc;
        DateTime = record.DateTime;
    }
}
