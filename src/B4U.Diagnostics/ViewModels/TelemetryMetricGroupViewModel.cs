using System.Collections.ObjectModel;

namespace B4U.Diagnostics.ViewModels;

/// <summary>
/// A visual group of related telemetry metric cards.
/// </summary>
public sealed class TelemetryMetricGroupViewModel
{
    public TelemetryMetricGroupViewModel(string title, IEnumerable<TelemetryMetricCardViewModel> cards)
    {
        Title = title;
        Cards = new ObservableCollection<TelemetryMetricCardViewModel>(cards);
    }

    public string Title { get; }

    public ObservableCollection<TelemetryMetricCardViewModel> Cards { get; }
}
