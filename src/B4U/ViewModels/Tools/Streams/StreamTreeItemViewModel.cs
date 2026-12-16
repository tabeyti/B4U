using B4U.Perforce.Records;
using System.Collections.ObjectModel;

namespace B4U.ViewModels.Tools.Streams;

public sealed class StreamTreeItemViewModel
{
    public StreamTreeItemViewModel(StreamRecord record)
    {
        Record = record;
    }

    public StreamRecord Record { get; }
    public ObservableCollection<StreamTreeItemViewModel> Children { get; } = [];
    public bool IsExpanded { get; set; } = true;
    public bool HasChildren => Children.Count > 0;
    public string Stream => Record.Stream;
    public string Name => Record.Name;
    public string Parent => Record.Parent;
    public string Type => Record.Type;
    public string Owner => Record.Owner;
}
