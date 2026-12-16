using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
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
    private const int MaxTelemetrySessions = 64;
    private const int MaxPendingTelemetryPackets = 5_000;
    private const int MaxTelemetryPacketsPerDrain = 1_000;
    private const int MaxCopiedVisibleLogEntries = 1_000;
    private const int SelectedLogContextEvents = 20;
    private const double SlowOperationThresholdMs = 1000;
    private static readonly Regex DurationPattern = new(
        @"\b(?:completed|finished)\s+in\s+(?<duration>\d+(?:\.\d+)?)\s*ms\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private readonly SerilogTextLogParser _parser = new();
    private readonly DispatcherTimer _tailTimer;
    private readonly List<DiagnosticLogEntry> _allLogEntries = [];
    private readonly Dictionary<Guid, TelemetrySessionViewModel> _sessionsById = [];
    private readonly object _pendingPacketsLock = new();
    private readonly Queue<TelemetryPacket> _pendingPackets = [];
    private LogTailReader? _tailReader;
    private DiagnosticsUdpReceiver? _receiver;
    private string _logPath = string.Empty;
    private string _searchText = string.Empty;
    private string _selectedLevelFilter = "All";
    private string _statusText = "Open a B4U log file or load the latest known log.";
    private string _telemetryStatus = "UDP listener stopped.";
    private DiagnosticLogEntry? _selectedLogEntry;
    private bool _followLog = true;
    private bool _slowOperationsOnly;
    private bool _warningsAndErrorsOnly;
    private bool _nativePayloadsOnly;
    private bool _wrapMetricCards = true;
    private string _selectedLogText = string.Empty;
    private int _selectedLogDocumentLine;
    private long? _preferredSelectedLogSequence;
    private bool _isListening;
    private int _udpPort = TelemetryProtocol.DefaultPort;
    private bool _telemetryDrainScheduled;
    private bool _disposed;
    private long _selectedLogScrollRequest;
    private long _telemetryScrollRequest;
    private bool _followTelemetry = true;

    public MainWindowViewModel()
        : this(startListening: true)
    {
    }

    // This constructor exists so tests can exercise viewer state without binding a live UDP port.
    internal MainWindowViewModel(bool startListening)
    {
        OpenPathCommand = new RelayCommand(OpenPath);
        OpenLatestDevLogCommand = new RelayCommand(OpenLatestDevLog);
        OpenLatestUserLogCommand = new RelayCommand(OpenLatestUserLog);
        ClearLogsCommand = new RelayCommand(ClearLogs);
        ShowWarningsAndErrorsCommand = new RelayCommand(ShowWarningsAndErrors);
        ToggleSlowOperationsCommand = new RelayCommand(ToggleSlowOperations);
        ToggleNativePayloadsCommand = new RelayCommand(ToggleNativePayloads);
        ClearLogFiltersCommand = new RelayCommand(ClearLogFilters);
        CopySelectedLogCommand = new RelayCommand(RequestCopySelectedLog);
        CopyVisibleLogsCommand = new RelayCommand(RequestCopyVisibleLogs);
        ToggleListeningCommand = new RelayCommand(ToggleListening);
        ClearTelemetryCommand = new RelayCommand(ClearTelemetry);

        LevelFilters = ["All", "Fatal", "Error", "Warning", "Information", "Debug", "Verbose", "Unknown"];
        MetricCards =
        [
            new TelemetryMetricCardViewModel("b4u.ui.dispatcher.latency", "Latency", "UI", warningThreshold: 32, criticalThreshold: 100),
            new TelemetryMetricCardViewModel("b4u.ui.dispatcher.latency.warnings", "Warnings", "UI", warningThreshold: 1, criticalThreshold: 5),
            new TelemetryMetricCardViewModel("b4u.perforce.commands.active", "Active", "Perforce", warningThreshold: 4, criticalThreshold: 10),
            new TelemetryMetricCardViewModel("b4u.perforce.commands.duration", "Duration", "Perforce", warningThreshold: 1000, criticalThreshold: 5000),
            new TelemetryMetricCardViewModel("b4u.perforce.commands.failed", "Failures", "Perforce", warningThreshold: 1, criticalThreshold: 3),
            new TelemetryMetricCardViewModel("b4u.swarm.requests.active", "Active", "Swarm", warningThreshold: 4, criticalThreshold: 10),
            new TelemetryMetricCardViewModel("b4u.swarm.requests.duration", "Duration", "Swarm", warningThreshold: 1000, criticalThreshold: 5000),
            new TelemetryMetricCardViewModel("b4u.swarm.requests.failed", "Failures", "Swarm", warningThreshold: 1, criticalThreshold: 3),
            new TelemetryMetricCardViewModel("b4u.process.working_set", "Working Set", "Process", warningThreshold: 1_500_000_000, criticalThreshold: 3_000_000_000),
            new TelemetryMetricCardViewModel("b4u.process.threads", "Threads", "Process", warningThreshold: 80, criticalThreshold: 150)
        ];
        MetricGroups = new ObservableCollection<TelemetryMetricGroupViewModel>(
            MetricCards
                .GroupBy(card => card.Group)
                .Select(group => new TelemetryMetricGroupViewModel(group.Key, group)));

        _tailTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _tailTimer.Tick += OnTailTimerTick;
        if (startListening)
        {
            StartListening();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<string>? CopyTextRequested;

    public ObservableCollection<DiagnosticLogEntry> LogEntries { get; } = [];

    public ObservableCollection<TelemetryRowViewModel> TelemetryRows { get; } = [];

    public ObservableCollection<TelemetrySessionViewModel> Sessions { get; } = [];

    public ObservableCollection<TelemetryMetricCardViewModel> MetricCards { get; }

    public ObservableCollection<TelemetryMetricGroupViewModel> MetricGroups { get; }

    public IReadOnlyList<string> LevelFilters { get; }

    public RelayCommand OpenPathCommand { get; }

    public RelayCommand OpenLatestDevLogCommand { get; }

    public RelayCommand OpenLatestUserLogCommand { get; }

    public RelayCommand ClearLogsCommand { get; }

    public RelayCommand ShowWarningsAndErrorsCommand { get; }

    public RelayCommand ToggleSlowOperationsCommand { get; }

    public RelayCommand ToggleNativePayloadsCommand { get; }

    public RelayCommand ClearLogFiltersCommand { get; }

    public RelayCommand CopySelectedLogCommand { get; }

    public RelayCommand CopyVisibleLogsCommand { get; }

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
                OnPropertyChanged(nameof(LogFilterSummary));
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
                OnPropertyChanged(nameof(LogFilterSummary));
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

                RefreshSelectedLogText();
            }
        }
    }

    public string SelectedLogText
    {
        get => _selectedLogText;
        private set
        {
            if (SetProperty(ref _selectedLogText, value))
            {
                OnPropertyChanged(nameof(HasSelectedLogText));
            }
        }
    }

    public bool HasSelectedLogText => !string.IsNullOrWhiteSpace(SelectedLogText);

    public int SelectedLogDocumentLine
    {
        get => _selectedLogDocumentLine;
        private set => SetProperty(ref _selectedLogDocumentLine, value);
    }

    public string LogFilterSummary
    {
        get
        {
            List<string> filters = [];
            if (!string.Equals(SelectedLevelFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                filters.Add(SelectedLevelFilter);
            }

            if (SlowOperationsOnly)
            {
                filters.Add($"slow >= {SlowOperationThresholdMs:n0} ms");
            }

            if (WarningsAndErrorsOnly)
            {
                filters.Add("warnings/errors");
            }

            if (NativePayloadsOnly)
            {
                filters.Add("native payloads");
            }

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filters.Add($"search \"{SearchText}\"");
            }

            return filters.Count == 0 ? "No filters" : string.Join(", ", filters);
        }
    }

    public long SelectedLogScrollRequest
    {
        get => _selectedLogScrollRequest;
        private set => SetProperty(ref _selectedLogScrollRequest, value);
    }

    public long TelemetryScrollRequest
    {
        get => _telemetryScrollRequest;
        private set => SetProperty(ref _telemetryScrollRequest, value);
    }

    public int LogEventCount => _allLogEntries.Count(entry => !entry.IsContinuation);

    public bool FollowLog
    {
        get => _followLog;
        set => SetProperty(ref _followLog, value);
    }

    public bool FollowTelemetry
    {
        get => _followTelemetry;
        set => SetProperty(ref _followTelemetry, value);
    }

    public bool SlowOperationsOnly
    {
        get => _slowOperationsOnly;
        set
        {
            if (SetProperty(ref _slowOperationsOnly, value))
            {
                OnPropertyChanged(nameof(LogFilterSummary));
                RebuildVisibleLogs();
            }
        }
    }

    public bool WarningsAndErrorsOnly
    {
        get => _warningsAndErrorsOnly;
        set
        {
            if (SetProperty(ref _warningsAndErrorsOnly, value))
            {
                OnPropertyChanged(nameof(LogFilterSummary));
                RebuildVisibleLogs();
            }
        }
    }

    public bool NativePayloadsOnly
    {
        get => _nativePayloadsOnly;
        set
        {
            if (SetProperty(ref _nativePayloadsOnly, value))
            {
                OnPropertyChanged(nameof(LogFilterSummary));
                RebuildVisibleLogs();
            }
        }
    }

    public bool WrapMetricCards
    {
        get => _wrapMetricCards;
        set => SetProperty(ref _wrapMetricCards, value);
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
        _tailTimer.Tick -= OnTailTimerTick;
        StopListening();
        _tailReader = null;
        _allLogEntries.Clear();
        lock (_pendingPacketsLock)
        {
            _pendingPackets.Clear();
            _telemetryDrainScheduled = false;
        }

        LogEntries.Clear();
        TelemetryRows.Clear();
        Sessions.Clear();
        _sessionsById.Clear();
        CopyTextRequested = null;
        PropertyChanged = null;
    }

    private async void OnTailTimerTick(object? sender, EventArgs e)
    {
        await ReadTailAsync().ConfigureAwait(true);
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
        RefreshSelectedLogText();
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

        if (preferFollow && FollowLog && LogEntries.Count > 0)
        {
            SelectedLogEntry = LogEntries[^1];
            SelectedLogScrollRequest++;
            return;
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
        }
    }

    private bool MatchesFilter(DiagnosticLogEntry entry)
    {
        if (WarningsAndErrorsOnly
            && entry.Level is not (DiagnosticLogLevel.Warning or DiagnosticLogLevel.Error or DiagnosticLogLevel.Fatal))
        {
            return false;
        }

        if (NativePayloadsOnly && !ContainsNativePayload(entry))
        {
            return false;
        }

        if (!string.Equals(SelectedLevelFilter, "All", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(entry.Level.ToString(), SelectedLevelFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return !SlowOperationsOnly || IsSlowOperation(entry);
        }

        bool matchesSearch = entry.Message.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || entry.SourceContext.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || entry.RawText.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
        return matchesSearch && (!SlowOperationsOnly || IsSlowOperation(entry));
    }

    private void ClearLogs()
    {
        _allLogEntries.Clear();
        LogEntries.Clear();
        SelectedLogEntry = null;
        RefreshSelectedLogText();
        OnPropertyChanged(nameof(LogEventCount));
        StatusText = "Log view cleared.";
    }

    private void ShowWarningsAndErrors()
    {
        SearchText = string.Empty;
        SelectedLevelFilter = "All";
        SlowOperationsOnly = false;
        WarningsAndErrorsOnly = true;
        StatusText = $"{LogEntries.Count:n0} warning/error events visible.";
    }

    private void ToggleSlowOperations()
    {
        SlowOperationsOnly = !SlowOperationsOnly;
    }

    private void ToggleNativePayloads()
    {
        NativePayloadsOnly = !NativePayloadsOnly;
        StatusText = NativePayloadsOnly
            ? $"{LogEntries.Count:n0} native payload events visible."
            : "Native payload filter cleared.";
    }

    private void ClearLogFilters()
    {
        SearchText = string.Empty;
        SelectedLevelFilter = "All";
        SlowOperationsOnly = false;
        WarningsAndErrorsOnly = false;
        NativePayloadsOnly = false;
        RebuildVisibleLogs();
    }

    private void RequestCopySelectedLog()
    {
        if (string.IsNullOrWhiteSpace(SelectedLogText))
        {
            StatusText = "No selected event to copy.";
            return;
        }

        CopyTextRequested?.Invoke(this, SelectedLogText);
        StatusText = "Selected event copied.";
    }

    private void RequestCopyVisibleLogs()
    {
        if (LogEntries.Count == 0)
        {
            StatusText = "No visible events to copy.";
            return;
        }

        int copiedCount = Math.Min(LogEntries.Count, MaxCopiedVisibleLogEntries);
        CopyTextRequested?.Invoke(
            this,
            string.Join(Environment.NewLine, LogEntries.Take(copiedCount).Select(entry => entry.RawText)));
        StatusText = copiedCount == LogEntries.Count
            ? $"{LogEntries.Count:n0} visible events copied."
            : $"{copiedCount:n0} of {LogEntries.Count:n0} visible events copied.";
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
        if (_disposed)
        {
            return;
        }

        bool shouldScheduleDrain = false;
        lock (_pendingPacketsLock)
        {
            _pendingPackets.Enqueue(packet);
            while (_pendingPackets.Count > MaxPendingTelemetryPackets)
            {
                _pendingPackets.Dequeue();
            }

            if (!_telemetryDrainScheduled)
            {
                _telemetryDrainScheduled = true;
                shouldScheduleDrain = true;
            }
        }

        if (shouldScheduleDrain)
        {
            Dispatcher.UIThread.Post(DrainTelemetryPackets, DispatcherPriority.Background);
        }
    }

    private void DrainTelemetryPackets()
    {
        if (_disposed)
        {
            return;
        }

        int processed = 0;
        while (processed < MaxTelemetryPacketsPerDrain)
        {
            TelemetryPacket packet;
            lock (_pendingPacketsLock)
            {
                if (_pendingPackets.Count == 0)
                {
                    _telemetryDrainScheduled = false;
                    return;
                }

                packet = _pendingPackets.Dequeue();
            }

            HandlePacket(packet);
            processed++;
        }

        Dispatcher.UIThread.Post(DrainTelemetryPackets, DispatcherPriority.Background);
    }

    private void HandlePacket(TelemetryPacket packet)
    {
        if (_disposed)
        {
            return;
        }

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

    // This helper exists so tests can validate packet-driven caps without relying on UDP timing.
    internal void ProcessTelemetryPacketForTesting(TelemetryPacket packet)
    {
        HandlePacket(packet);
    }

    internal void ProcessLogEntriesForTesting(IReadOnlyList<DiagnosticLogEntry> entries)
    {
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
        RefreshSelectedLogText();
    }

    private void UpdateSession(TelemetryHello hello)
    {
        if (!_sessionsById.TryGetValue(hello.SessionId, out TelemetrySessionViewModel? session))
        {
            PruneSessionsIfNeeded();
            session = new TelemetrySessionViewModel(hello.SessionId);
            _sessionsById.Add(hello.SessionId, session);
            Sessions.Add(session);
        }

        session.DisplayName = string.IsNullOrWhiteSpace(hello.AppName) ? hello.ProcessName : hello.AppName;
        session.ProcessText = $"{hello.ProcessName} PID {hello.ProcessId} on {hello.MachineName}";
        session.LastSeen = hello.Timestamp;
    }

    private void PruneSessionsIfNeeded()
    {
        if (Sessions.Count < MaxTelemetrySessions)
        {
            return;
        }

        TelemetrySessionViewModel oldestSession = Sessions
            .OrderBy(session => session.LastSeen)
            .First();
        Sessions.Remove(oldestSession);
        _sessionsById.Remove(oldestSession.SessionId);
    }

    private void AddTelemetryRow(TelemetryRowViewModel row)
    {
        TelemetryRows.Add(row);
        while (TelemetryRows.Count > MaxTelemetryRows)
        {
            TelemetryRows.RemoveAt(0);
        }

        if (FollowTelemetry)
        {
            TelemetryScrollRequest++;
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

    private string BuildSelectedLogText(out int selectedDocumentLine)
    {
        DiagnosticLogEntry? selected = SelectedLogEntry;
        if (selected is null)
        {
            selectedDocumentLine = 0;
            return string.Empty;
        }

        int selectedIndex = _allLogEntries.FindIndex(entry => entry.Sequence == selected.Sequence);
        if (selectedIndex < 0)
        {
            selectedDocumentLine = 1;
            return selected.RawText;
        }

        int firstContextIndex = FindContextStart(selectedIndex);
        int lastContextIndex = FindContextEnd(selectedIndex);
        List<string> lines = [];
        selectedDocumentLine = 0;
        for (int i = firstContextIndex; i <= lastContextIndex; i++)
        {
            DiagnosticLogEntry entry = _allLogEntries[i];
            if (i == selectedIndex)
            {
                selectedDocumentLine = lines.Count + 1;
            }

            lines.Add(entry.RawText);
        }

        return string.Join(Environment.NewLine, lines);
    }

    private void RefreshSelectedLogText()
    {
        SelectedLogText = BuildSelectedLogText(out int selectedDocumentLine);
        SelectedLogDocumentLine = selectedDocumentLine;
    }

    private int FindContextStart(int selectedIndex)
    {
        int eventCount = 0;
        for (int i = selectedIndex - 1; i >= 0; i--)
        {
            if (!_allLogEntries[i].IsContinuation)
            {
                eventCount++;
                if (eventCount > SelectedLogContextEvents)
                {
                    return i + 1;
                }
            }
        }

        return 0;
    }

    private int FindContextEnd(int selectedIndex)
    {
        int eventCount = 0;
        for (int i = selectedIndex + 1; i < _allLogEntries.Count; i++)
        {
            if (!_allLogEntries[i].IsContinuation)
            {
                eventCount++;
                if (eventCount > SelectedLogContextEvents)
                {
                    return i - 1;
                }
            }
        }

        return _allLogEntries.Count - 1;
    }

    private static bool IsSlowOperation(DiagnosticLogEntry entry)
    {
        Match match = DurationPattern.Match(entry.Message);
        return match.Success
            && double.TryParse(match.Groups["duration"].Value, out double duration)
            && duration >= SlowOperationThresholdMs;
    }

    private static bool ContainsNativePayload(DiagnosticLogEntry entry)
    {
        return entry.RawText.Contains("payload=", StringComparison.OrdinalIgnoreCase)
            || entry.RawText.Contains("Native output callback", StringComparison.OrdinalIgnoreCase)
            || entry.RawText.Contains("Native progress", StringComparison.OrdinalIgnoreCase);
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
