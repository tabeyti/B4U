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
    private string _statsText = "min -  avg -  max -";
    private string _severity = "Normal";
    private double _sum;
    private double _min;
    private double _max;
    private int _sampleCount;

    public TelemetryMetricCardViewModel(
        string instrumentName,
        string title,
        string group,
        double warningThreshold = double.PositiveInfinity,
        double criticalThreshold = double.PositiveInfinity)
    {
        InstrumentName = instrumentName;
        Title = title;
        Group = group;
        WarningThreshold = warningThreshold;
        CriticalThreshold = criticalThreshold;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string InstrumentName { get; }

    public string Title { get; }

    public string Group { get; }

    public double WarningThreshold { get; }

    public double CriticalThreshold { get; }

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

    public string StatsText
    {
        get => _statsText;
        private set => SetProperty(ref _statsText, value);
    }

    public string Severity
    {
        get => _severity;
        private set => SetProperty(ref _severity, value);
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
        _sampleCount++;
        _sum += value;
        if (_sampleCount == 1)
        {
            _min = value;
            _max = value;
        }
        else
        {
            _min = Math.Min(_min, value);
            _max = Math.Max(_max, value);
        }

        StatsText = $"min {FormatCompact(_min)}  avg {FormatCompact(_sum / _sampleCount)}  max {FormatCompact(_max)}";
        Severity = value >= CriticalThreshold
            ? "Critical"
            : value >= WarningThreshold
                ? "Warning"
                : "Normal";
    }

    public void Clear()
    {
        Points.Clear();
        ValueText = "-";
        Subtitle = "No samples";
        StatsText = "min -  avg -  max -";
        Severity = "Normal";
        _sum = 0;
        _min = 0;
        _max = 0;
        _sampleCount = 0;
    }

    private static string FormatCompact(double value)
    {
        double absolute = Math.Abs(value);
        if (absolute >= 1024 * 1024)
        {
            return $"{value / (1024 * 1024):n1}M";
        }

        if (absolute >= 1000)
        {
            return $"{value / 1000:n1}k";
        }

        return value % 1 == 0 ? value.ToString("n0") : value.ToString("n1");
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
