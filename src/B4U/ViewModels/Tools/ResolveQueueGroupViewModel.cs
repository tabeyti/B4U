using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Represents a non-selectable queue header for a changelist group in the resolve tool.
/// </summary>
public partial class ResolveQueueGroupViewModel : ViewModelBase
{
    [Reactive] private int _remainingCount;

    public ResolveQueueGroupViewModel(string changeId, int remainingCount)
    {
        ChangeId = string.IsNullOrWhiteSpace(changeId) ? "default" : changeId;
        RemainingCount = remainingCount;
    }

    public string ChangeId { get; }
}
