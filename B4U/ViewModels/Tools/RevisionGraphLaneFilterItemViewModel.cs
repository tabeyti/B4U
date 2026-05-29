using B4U.ViewModels;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

public sealed partial class RevisionGraphLaneFilterItemViewModel : ViewModelBase
{
    public RevisionGraphLaneFilterItemViewModel(string depotFile, bool isVisible)
    {
        DepotFile = depotFile;
        _isVisible = isVisible;
    }

    public string DepotFile { get; }

    [Reactive] private bool _isVisible;
}
