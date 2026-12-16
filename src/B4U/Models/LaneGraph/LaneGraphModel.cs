using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.Models.LaneGraph;

/// <summary>
/// Mutable lane graph projection consumed by direct-draw graph controls.
/// </summary>
public class LaneGraphModel : INotifyPropertyChanged
{
    private IColumnAxis? _columnAxis;

    public ObservableCollection<Lane> Lanes { get; } = new();

    public ObservableCollection<LaneNode> Nodes { get; } = new();

    public ObservableCollection<LaneEdge> Edges { get; } = new();

    public IColumnAxis? ColumnAxis
    {
        get => _columnAxis;
        set
        {
            if (!ReferenceEquals(_columnAxis, value))
            {
                _columnAxis = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
