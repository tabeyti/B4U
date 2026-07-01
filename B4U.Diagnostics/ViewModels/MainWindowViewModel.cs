using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using B4U.Diagnostics.Core.Models;
using B4U.Diagnostics.Core.Services;
using ProDiagnostics.Transport;

namespace B4U.Diagnostics.ViewModels;

/// <summary>
/// Main diagnostics viewer state and commands.
/// </summary>
public sealed class MainWindowViewModel : INotifyPropertyChanged, IDisposable
{
    private const int MaxLogEntries = 25_000;
    private const int MaxTelemetryRows = 10_000;
    private readonly SerilogTextLogParser _parser = new();
    private readonly DispatcherTimer _tailTimer;
    private readonly List<DiagnosticLogEntry> _allLogEntries = [];
    private readonly Dictionary<Guid, TelemetrySessionViewModel> _sessionsById = [];
    private LogTailReader? _tailReader;
    private DiagnosticsUdpReceiver? _receiver;
    private string _logPath = string.Empty;
    private string _searchText = string.Empty;
    private string _selectedLevelFilter = "All";
    private string _statusText = "Open a B4U log file or load the latest known log.";
    private string _telemetryStatus = "UDP listener stopped.";
    private DiagnosticLogEntry? _selectedLogEntry;
    private bool _followLog = true;
    private long? _preferredSelectedLogSequence;
    private bool _isListening;
    private int _udpPort = TelemetryProtocol.DefaultPort;
    private bool _disposed;
    private long _selectedLogScrollRequest;

    public MainWindowViewModel()
    {
        OpenPathCommand = new RelayCommand(OpenPath);
        OpenLatestDevLogCommand = new RelayCommand(OpenLatestDevLog);
        OpenLatestUserLogCommand = new RelayCommand(OpenLatestUserLog);
        ClearLogsCommand = new RelayCommand(ClearLogs);
        ToggleListeningCommand = new RelayCommand(ToggleListening);
        ClearTelemetryCommand = new RelayCommand(ClearTelemetry);

        LevelFilters = ["All", "Fatal", "Error", "Warning", "Information", "Debug", "Verbose", "Unknown"];
        MetricCards =
        [
            new TelemetryMetricCardViewModel("b4u.ui.dispatcher.latency", "UI Latency"),
            new TelemetryMetricCardViewModel("b4u.process.working_set", "Working Set"),
            new TelemetryMetricCardViewModel("b4u.process.threads", "Threads"),
            new TelemetryMetricCardViewModel("b4u.perforce.commands.active", "P4 Active"),
            new TelemetryMetricCardViewModel("b4u.swarm.requests.active", "Swarm Active"),
            new TelemetryMetricCardViewModel("b4u.perforce.commands.duration", "P4 Duration"),
            new TelemetryMetricCardViewModel("b4u.swarm.requests.duration", "Swarm Duration"),
            new TelemetryMetricCardViewModel("b4u.ui.dispatcher.latency.warnings", "UI Warnings"),
            new TelemetryMetricCardViewModel("b4u.perforce.commands.failed", "P4 Failures"),
            new TelemetryMetricCardViewModel("b4u.swarm.requests.failed", "Swarm Failures")
        ];

        _tailTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _tailTimer.Tick += async (_, _) => await ReadTailAsync().ConfigureAwait(true);
        StartListening();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DiagnosticLogEntry> LogEntries { get; } = [];

    public ObservableCollection<TelemetryRowViewModel> TelemetryRows { get; } = [];

    public ObservableCollection<TelemetrySessionViewModel> Sessions { get; } = [];

    public ObservableCollection<TelemetryMetricCardViewModel> MetricCards { get; }

    public IReadOnlyList<string> LevelFilters { get; }

    public RelayCommand OpenPathCommand { get; }

    public RelayCommand OpenLatestDevLogCommand { get; }

    public RelayCommand OpenLatestUserLogCommand { get; }

    public RelayCommand ClearLogsCommand { get; }

    public RelayCommand ToggleListeningCommand { get; }

    public RelayCommand ClearTelemetryCommand { get; }

    public string LogPath
    {
        get => _logPath;
        set => SetProperty(ref _logPath, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                RebuildVisibleLogs();
            }
        }
    }

    public string SelectedLevelFilter
    {
        get => _selectedLevelFilter;
        set
        {
            if (SetProperty(ref _selectedLevelFilter, value))
            {
                RebuildVisibleLogs();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string TelemetryStatus
    {
        get => _telemetryStatus;
        private set => SetProperty(ref _telemetryStatus, value);
    }

    public DiagnosticLogEntry? SelectedLogEntry
    {
        get => _selectedLogEntry;
        set
        {
            if (SetProperty(ref _selectedLogEntry, value))
            {
                if (value is not null)
                {
                    _preferredSelectedLogSequence = value.Sequence;
                }

                OnPropertyChanged(nameof(SelectedLogText));
            }
        }
    }

    public string SelectedLogText => BuildSelectedLogText();

    public long SelectedLogScrollRequest
    {
        get => _selectedLogScrollRequest;
        private set => SetProperty(ref _selectedLogScrollRequest, value);
    }

    public int LogEventCount => _allLogEntries.Count(entry => !entry.IsContinuation);

    public bool FollowLog
    {
        get => _followLog;
        set => SetProperty(ref _followLog, value);
    }

    public bool IsListening
    {
        get => _isListening;
        private set
        {
            if (SetProperty(ref _isListening, value))
            {
                OnPropertyChanged(nameof(ListeningButtonText));
            }
        }
    }

    public int UdpPort
    {
        get => _udpPort;
        set => SetProperty(ref _udpPort, value);
    }

    public string ListeningButtonText => IsListening ? "Stop UDP" : "Listen UDP";

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tailTimer.Stop();
        StopListening();
    }

    private void OpenLatestDevLog()
    {
        string? path = KnownLogFolders.FindLatestLogFile(KnownLogFolders.DevelopmentLogs);
        if (path is null)
        {
            StatusText = $"No log files found in {KnownLogFolders.DevelopmentLogs}.";
            return;
        }

        LogPath = path;
        OpenPath();
    }

    private void OpenLatestUserLog()
    {
        string? path = KnownLogFolders.FindLatestLogFile(KnownLogFolders.UserLogs);
        if (path is null)
        {
            StatusText = $"No log files found in {KnownLogFolders.UserLogs}.";
            return;
        }

        LogPath = path;
        OpenPath();
    }

    private void OpenPath()
    {
        if (string.IsNullOrWhiteSpace(LogPath))
        {
            StatusText = "Enter a log file path first.";
            return;
        }

        try
        {
            _tailReader = new LogTailReader(_parser);
            _tailReader.Open(LogPath, startAtEnd: false);
            _allLogEntries.Clear();
            LogEntries.Clear();
            SelectedLogEntry = null;
            StatusText = $"Opened {LogPath}.";
            _tailTimer.Start();
        }
        catch (Exception ex)
        {
            StatusText = $"Could not open log: {ex.Message}";
        }
    }

    private async Task ReadTailAsync()
    {
        if (_tailReader is null)
        {
            return;
        }

        IReadOnlyList<DiagnosticLogEntry> entries;
        try
        {
            entries = await _tailReader.ReadNewEntriesAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusText = $"Could not read log: {ex.Message}";
            return;
        }

        if (entries.Count == 0)
        {
            return;
        }

        foreach (DiagnosticLogEntry entry in entries)
        {
            _allLogEntries.Add(entry);
        }

        while (_allLogEntries.Count > MaxLogEntries)
        {
            _allLogEntries.RemoveAt(0);
        }

        RebuildVisibleLogs(preferFollow: true);
        OnPropertyChanged(nameof(LogEventCount));
        OnPropertyChanged(nameof(SelectedLogText));
        StatusText = $"{_allLogEntries.Count:n0} events loaded from {Path.GetFileName(_tailReader.FilePath)}.";
    }

    private void RebuildVisibleLogs(bool preferFollow = false)
    {
        long? selectedSequence = _preferredSelectedLogSequence ?? SelectedLogEntry?.Sequence;
        LogEntries.Clear();
        foreach (DiagnosticLogEntry entry in _allLogEntries)
        {
            if (!MatchesFilter(entry))
            {
                continue;
            }

            LogEntries.Add(entry);
        }

        DiagnosticLogEntry? restoredSelection = null;
        if (selectedSequence.HasValue)
        {
            restoredSelection = LogEntries.FirstOrDefault(entry => entry.Sequence == selectedSequence.Value);
        }

        if (restoredSelection is not null)
        {
            SelectedLogEntry = restoredSelection;
            SelectedLogScrollRequest++;
            return;
        }

        if (preferFollow && FollowLog && LogEntries.Count > 0)
        {
            SelectedLogEntry = LogEntries[^1];
            SelectedLogScrollRequest++;
        }
    }

    private bool MatchesFilter(DiagnosticLogEntry entry)
    {
        if (!string.Equals(SelectedLevelFilter, "All", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(entry.Level.ToString(), SelectedLevelFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return entry.Message.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || entry.SourceContext.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || entry.RawText.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    private void ClearLogs()
    {
        _allLogEntries.Clear();
        LogEntries.Clear();
        SelectedLogEntry = null;
        OnPropertyChanged(nameof(LogEventCount));
        StatusText = "Log view cleared.";
    }

    private void ToggleListening()
    {
        if (IsListening)
        {
            StopListening();
        }
        else
        {
            StartListening();
        }
    }

    private void StartListening()
    {
        StopListening();

        try
        {
            _receiver = new DiagnosticsUdpReceiver(UdpPort);
            _receiver.PacketReceived += OnPacketReceived;
            _receiver.Start();
            IsListening = true;
            TelemetryStatus = $"Listening on UDP {UdpPort}. Enable B4U Diagnostics.EnableUdpTelemetry to publish.";
        }
        catch (Exception ex)
        {
            TelemetryStatus = $"Could not listen on UDP {UdpPort}: {ex.Message}";
        }
    }

    private void StopListening()
    {
        if (_receiver is null)
        {
            IsListening = false;
            return;
        }

        _receiver.PacketReceived -= OnPacketReceived;
        _receiver.Dispose();
        _receiver = null;
        IsListening = false;
        TelemetryStatus = "UDP listener stopped.";
    }

    private void OnPacketReceived(TelemetryPacket packet, System.Net.IPEndPoint endpoint)
    {
        Dispatcher.UIThread.Post(() => HandlePacket(packet));
    }

    private void HandlePacket(TelemetryPacket packet)
    {
        switch (packet)
        {
            case TelemetryHello hello:
                UpdateSession(hello);
                AddTelemetryRow(new TelemetryRowViewModel(
                    hello.Timestamp,
                    "Hello",
                    hello.AppName,
                    $"{hello.ProcessName} PID {hello.ProcessId}",
                    hello.MachineName,
                    hello.SessionId));
                break;
            case TelemetryActivity activity:
                AddTelemetryRow(new TelemetryRowViewModel(
                    activity.Timestamp,
                    "Activity",
                    activity.Name,
                    $"{activity.Duration.TotalMilliseconds:n1} ms",
                    FormatTags(activity.Tags),
                    activity.SessionId));
                break;
            case TelemetryMetric metric:
                UpdateMetricCard(metric);
                AddTelemetryRow(new TelemetryRowViewModel(
                    metric.Timestamp,
                    "Metric",
                    $"{metric.MeterName}/{metric.InstrumentName}",
                    $"{metric.Value.AsDouble():n2} {metric.Unit}".Trim(),
                    FormatTags(metric.Tags),
                    metric.SessionId));
                break;
        }

        TelemetryStatus = $"{TelemetryRows.Count:n0} UDP telemetry packets received from {Sessions.Count:n0} session(s). Last packet {packet.Timestamp.LocalDateTime:HH:mm:ss}.";
    }

    private void UpdateSession(TelemetryHello hello)
    {
        if (!_sessionsById.TryGetValue(hello.SessionId, out TelemetrySessionViewModel? session))
        {
            session = new TelemetrySessionViewModel(hello.SessionId);
            _sessionsById.Add(hello.SessionId, session);
            Sessions.Add(session);
        }

        session.DisplayName = string.IsNullOrWhiteSpace(hello.AppName) ? hello.ProcessName : hello.AppName;
        session.ProcessText = $"{hello.ProcessName} PID {hello.ProcessId} on {hello.MachineName}";
        session.LastSeen = hello.Timestamp;
    }

    private void AddTelemetryRow(TelemetryRowViewModel row)
    {
        TelemetryRows.Add(row);
        while (TelemetryRows.Count > MaxTelemetryRows)
        {
            TelemetryRows.RemoveAt(0);
        }
    }

    private void ClearTelemetry()
    {
        TelemetryRows.Clear();
        Sessions.Clear();
        _sessionsById.Clear();
        foreach (TelemetryMetricCardViewModel metricCard in MetricCards)
        {
            metricCard.Clear();
        }

        TelemetryStatus = IsListening
            ? $"Listening on UDP {UdpPort}. Enable B4U Diagnostics.EnableUdpTelemetry to publish."
            : "UDP telemetry cleared.";
    }

    private void UpdateMetricCard(TelemetryMetric metric)
    {
        for (int i = 0; i < MetricCards.Count; i++)
        {
            TelemetryMetricCardViewModel card = MetricCards[i];
            if (!string.Equals(card.InstrumentName, metric.InstrumentName, StringComparison.Ordinal))
            {
                continue;
            }

            double value = metric.Value.AsDouble();
            card.AddSample(metric.Timestamp, value, FormatMetricValue(metric.InstrumentName, value, metric.Unit));
            return;
        }
    }

    private string BuildSelectedLogText()
    {
        DiagnosticLogEntry? selected = SelectedLogEntry;
        if (selected is null)
        {
            return string.Empty;
        }

        int selectedIndex = _allLogEntries.FindIndex(entry => entry.Sequence == selected.Sequence);
        if (selectedIndex < 0)
        {
            return selected.RawText;
        }

        List<string> lines = [selected.RawText];
        for (int i = selectedIndex + 1; i < _allLogEntries.Count; i++)
        {
            DiagnosticLogEntry entry = _allLogEntries[i];
            if (!entry.IsContinuation)
            {
                break;
            }

            lines.Add(entry.RawText);
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatMetricValue(string instrumentName, double value, string unit)
    {
        if (instrumentName == "b4u.process.working_set")
        {
            return $"{value / (1024 * 1024):n1} MB";
        }

        if (unit.Equals("ms", StringComparison.OrdinalIgnoreCase))
        {
            return $"{value:n1} ms";
        }

        if (!string.IsNullOrWhiteSpace(unit))
        {
            return $"{value:n0} {unit}";
        }

        return value % 1 == 0 ? value.ToString("n0") : value.ToString("n2");
    }

    private static string FormatTags(IReadOnlyList<TelemetryTag> tags)
    {
        if (tags.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(", ", tags.Select(tag => $"{tag.Key}={tag.Value}"));
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
