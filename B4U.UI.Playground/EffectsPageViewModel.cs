using System.Collections.ObjectModel;

namespace B4U.UI.Playground;

/// <summary>
/// Supplies lightweight samples for event-driven effects.
/// </summary>
public sealed class EffectsPageViewModel : PlaygroundPageViewModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EffectsPageViewModel"/> class.
    /// </summary>
    public EffectsPageViewModel()
        : base(
            "Effects",
            "Hover borders",
            "Compare a shared Avalonia conic-brush animation with an isolated SkSL experiment.")
    {
        IndicatorItems =
        [
            new PlaygroundToolBarItem("effect-one", "1", "First", "Shared hover plane target"),
            new PlaygroundToolBarItem("effect-two", "2", "Second", "No per-button animation host"),
            new PlaygroundToolBarItem("effect-three", "3", "Third", "Timer sleeps outside hover")
        ];
    }

    /// <summary>
    /// Gets compact items used to demonstrate the production hover indicator.
    /// </summary>
    public ObservableCollection<PlaygroundToolBarItem> IndicatorItems { get; }
}
