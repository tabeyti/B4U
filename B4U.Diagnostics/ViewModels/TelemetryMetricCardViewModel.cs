using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.Diagnostics.ViewModels;

/// <summary>
/// Current value and rolling samples for a telemetry metric summary card.
/// </summary>
public sealed class TelemetryMetricCardViewModel : INotifyPropertyChanged
{
    private const int MaxPoints = 120;
    private string _valueText = "-";
    private string _subtitle = "No samples";

    public TelemetryMetricCardViewModel(string instrumentName, string title)
    {
        InstrumentName = instrumentName;
        Title = title;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string InstrumentName { get; }

    public string Title { get; }

    public ObservableCollection<double> Points { get; } = [];

    public string ValueText
    {
        get => _valueText;
        private set => SetProperty(ref _valueText, value);
    }

    public string Subtitle
    {
        get => _subtitle;
        private set => SetProperty(ref _subtitle, value);
    }

    public void AddSample(DateTimeOffset timestamp, double value, string valueText)
    {
        Points.Add(value);
        while (Points.Count > MaxPoints)
        {
            Points.RemoveAt(0);
        }

        ValueText = valueText;
        Subtitle = $"Last sample {timestamp.LocalDateTime:HH:mm:ss}";
    }

    public void Clear()
    {
        Points.Clear();
        ValueText = "-";
        Subtitle = "No samples";
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
