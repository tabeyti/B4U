using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.LaneGrapher.LaneGraph;

public class LaneGraphModel : INotifyPropertyChanged
{
    public ObservableCollection<Lane>     Lanes { get; } = new();
    public ObservableCollection<LaneNode> Nodes { get; } = new();
    public ObservableCollection<LaneEdge> Edges { get; } = new();

    private IColumnAxis? _columnAxis;

    public IColumnAxis? ColumnAxis
    {
        get => _columnAxis;
        set
        {
            if (ReferenceEquals(_columnAxis, value)) return;
            _columnAxis = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
