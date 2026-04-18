using Dock.Model.ReactiveUI.Controls;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Read-only annotated source document hosted inside the Blame tool.
/// </summary>
public partial class BlameDocumentViewModel : Document
{
    public const string DefaultTitle = "Blame";

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;
    private readonly Func<string, Task> _openChangeAsync;
    private Func<BlameDocumentViewModel, Task>? _openSnapshotAsync;
    private BlameRequest? _lastRequest;

    [Reactive] private BlameFile _blameFile = new();
    [Reactive] private bool _isLoading;
    [Reactive] private bool _wordWrapEnabled;
    [Reactive] private int _fontSize = 12;
    [Reactive] private string _blameDisplayLabel = "No file selected";
    [Reactive] private string _blameDisplayTooltip = string.Empty;
    [Reactive] private bool _isLivePreview;
    [Reactive] private BlameTraceMode _traceMode = BlameTraceMode.Direct;
    [Reactive] private bool _showDeletedLines;
    [Reactive] private BlameWhitespaceMode _whitespaceMode = BlameWhitespaceMode.None;
    [Reactive] private string? _selectedChange;

    public string IconKey { get; set; } = "mdi-account-search-outline";

    public IReadOnlyList<BlameTraceMode> TraceModeValues { get; } =
        [BlameTraceMode.Direct, BlameTraceMode.Branches, BlameTraceMode.Integrations];

    public IReadOnlyList<BlameWhitespaceMode> WhitespaceModeValues { get; } =
        [BlameWhitespaceMode.None, BlameWhitespaceMode.IgnoreLineEndings, BlameWhitespaceMode.IgnoreWhitespaceChanges, BlameWhitespaceMode.IgnoreAllWhitespace];

    /// <summary>
    /// Interaction to update the editor after blame content changes. Input is target line, or 0 for home.
    /// </summary>
    public Interaction<int, bool> UpdateBlameEditorInteraction { get; } = new();

    public Interaction<bool, bool> ToggleWordWrapInteraction { get; } = new();

    public Dictionary<string, BlameFile> Cache { get; } = [];

    public Dictionary<string, BlameChangeMetadata> MetadataByChange { get; } = [];

    public bool CanOpenSnapshot => !string.IsNullOrWhiteSpace(BlameFile.FileSpec);

    public BlameDocumentViewModel(
        ILogger logger,
        PerforceService perforceService,
        IClipboardService clipboardService,
        INotificationService notificationService,
        Func<string, Task> openChangeAsync)
    {
        _logger = logger;
        _perforceService = perforceService;
        _clipboardService = clipboardService;
        _notificationService = notificationService;
        _openChangeAsync = openChangeAsync;

        Title = DefaultTitle;
        CanClose = true;
        CanFloat = false;
        CanPin = false;
        CanDockAsDocument = false;
        UpdateBlameDisplay(new BlameFile());

        this.WhenAnyValue(vm => vm.IsLivePreview)
            .Skip(1)
            .Subscribe(_ => UpdateBlameDisplay(BlameFile));
    }

    public void SetOpenSnapshotAction(Func<BlameDocumentViewModel, Task> openSnapshotAsync)
    {
        _openSnapshotAsync = openSnapshotAsync;
        this.RaisePropertyChanged(nameof(CanOpenSnapshot));
    }

    public void ApplyDisplayPreferencesFrom(BlameDocumentViewModel source)
    {
        WordWrapEnabled = source.WordWrapEnabled;
        FontSize = source.FontSize;
        TraceMode = source.TraceMode;
        ShowDeletedLines = source.ShowDeletedLines;
        WhitespaceMode = source.WhitespaceMode;
    }

    public async Task ProcessBlameRequestAsync(BlameRequest request)
    {
        _lastRequest = request;
        TraceMode = request.TraceMode;
        ShowDeletedLines = request.ShowDeletedLines;
        WhitespaceMode = request.WhitespaceMode;
        await LoadBlameAsync(request, targetLine: 0, preserveOptions: false);
    }

    public async Task OpenChangeAsync(string? change)
    {
        if (string.IsNullOrWhiteSpace(change))
        {
            return;
        }

        SelectedChange = change;
        await _openChangeAsync(change);
    }

    public void SelectChange(string? change)
    {
        SelectedChange = change;
    }

    public string GetTooltipForLine(int lineNumber)
    {
        if (lineNumber < 1 || lineNumber > BlameFile.Lines.Count)
        {
            return string.Empty;
        }

        BlameLine line = BlameFile.Lines[lineNumber - 1];
        if (string.IsNullOrWhiteSpace(line.Change))
        {
            return string.Empty;
        }

        if (!MetadataByChange.TryGetValue(line.Change, out BlameChangeMetadata? metadata))
        {
            string submitted = line.SubmittedAt.HasValue ? line.SubmittedAt.Value.ToString("g") : "Unknown date";
            return $"Change {line.Change}\n{line.User}\n{submitted}";
        }

        string date = metadata.SubmittedAt.HasValue ? metadata.SubmittedAt.Value.ToString("g") : "Unknown date";
        string age = metadata.SubmittedAt.HasValue ? FormatRelativeAge(metadata.SubmittedAt.Value) : string.Empty;
        string description = string.IsNullOrWhiteSpace(metadata.Description)
            ? string.Empty
            : metadata.Description.Trim();

        return $"Change {metadata.Change}\n{metadata.User}  {date} {age}\n{description}";
    }

    public void Reset()
    {
        Cache.Clear();
        MetadataByChange.Clear();
        BlameFile = new BlameFile();
        SelectedChange = null;
        _lastRequest = null;
        IsLoading = false;
        UpdateBlameDisplay(BlameFile);
        this.RaisePropertyChanged(nameof(CanOpenSnapshot));
    }

    public bool MatchesRequest(BlameRequest request) =>
        _lastRequest != null &&
        string.Equals(BuildRequestIdentity(_lastRequest), BuildRequestIdentity(request), StringComparison.Ordinal);

    [ReactiveCommand]
    private async Task ToggleWordWrap()
    {
        await ToggleWordWrapInteraction.Handle(WordWrapEnabled).ToTask();
    }

    [ReactiveCommand]
    private async Task CopyFileText()
    {
        await _clipboardService.SetTextAsync(BlameFile.Text);
    }

    [ReactiveCommand]
    private async Task OpenSnapshot()
    {
        if (_openSnapshotAsync == null || !CanOpenSnapshot)
        {
            return;
        }

        await _openSnapshotAsync(this);
    }

    [ReactiveCommand]
    private async Task RefreshBlame()
    {
        if (_lastRequest == null)
        {
            return;
        }

        await LoadBlameAsync(_lastRequest.WithOptions(TraceMode, ShowDeletedLines, WhitespaceMode), targetLine: 0, preserveOptions: true);
    }

    private async Task LoadBlameAsync(BlameRequest request, int targetLine, bool preserveOptions)
    {
        string key = BuildRequestIdentity(request);
        try
        {
            IsLoading = true;
            if (!Cache.TryGetValue(key, out BlameFile? blameFile))
            {
                blameFile = await _perforceService.AnnotateAsync(request);
                Cache[key] = blameFile;
            }

            BlameFile = blameFile;
            _lastRequest = request;
            await HydrateMetadataAsync(blameFile);
            UpdateBlameDisplay(blameFile);
            this.RaisePropertyChanged(nameof(CanOpenSnapshot));
            await NotifyEditorAsync(targetLine);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed loading blame for {FileSpec}", request.FileSpec);
            await _notificationService.NotifyError(ex, "Blame failed");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task HydrateMetadataAsync(BlameFile blameFile)
    {
        List<string> missingChanges = blameFile.Lines
            .Select(line => line.Change)
            .Where(change => !string.IsNullOrWhiteSpace(change) && !MetadataByChange.ContainsKey(change))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (missingChanges.Count == 0)
        {
            return;
        }

        try
        {
            IReadOnlyList<DescribeRecord> records = await _perforceService.DescribeAsync(missingChanges, numFiles: 0);
            foreach (DescribeRecord record in records)
            {
                if (string.IsNullOrWhiteSpace(record.Change))
                {
                    continue;
                }

                MetadataByChange[record.Change] = new BlameChangeMetadata
                {
                    Change = record.Change,
                    User = record.User,
                    Client = record.Client,
                    SubmittedAt = record.Time > 0 ? record.DateTime : null,
                    Description = record.Desc
                };
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed hydrating blame change metadata for {FileSpec}", blameFile.FileSpec);
        }
    }

    private async Task NotifyEditorAsync(int targetLine)
    {
        const int maxRetries = 10;
        const int retryDelayMs = 50;
        for (int attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                await UpdateBlameEditorInteraction.Handle(targetLine).ToTask();
                return;
            }
            catch (UnhandledInteractionException<int, bool>)
            {
                if (attempt < maxRetries - 1)
                {
                    await Task.Delay(retryDelayMs);
                }
            }
        }
    }

    private void UpdateBlameDisplay(BlameFile file)
    {
        string titlePrefix = IsLivePreview ? "Preview" : DefaultTitle;
        if (string.IsNullOrWhiteSpace(file.FileSpec))
        {
            BlameDisplayLabel = "No file selected";
            BlameDisplayTooltip = string.Empty;
            Title = IsLivePreview ? "Preview" : DefaultTitle;
            return;
        }

        string display = FormatSpecForDisplay(file.FileSpec);
        BlameDisplayLabel = display;
        BlameDisplayTooltip = file.FileSpec;
        Title = $"{titlePrefix}: {display}";
    }

    private static string FormatSpecForDisplay(string spec)
    {
        string normalized = spec.Replace('\\', '/');
        int lastSlash = normalized.LastIndexOf('/');
        return lastSlash >= 0 && lastSlash < normalized.Length - 1
            ? normalized[(lastSlash + 1)..]
            : normalized;
    }

    private static string BuildRequestIdentity(BlameRequest request) =>
        string.Join("|", request.FileSpec, request.TraceMode, request.ShowDeletedLines ? "1" : "0", request.WhitespaceMode);

    private static string FormatRelativeAge(DateTime submittedAt)
    {
        TimeSpan age = DateTime.Now - submittedAt;
        if (age.TotalDays >= 365)
        {
            return $"({(int)(age.TotalDays / 365)}y ago)";
        }

        if (age.TotalDays >= 1)
        {
            return $"({(int)age.TotalDays}d ago)";
        }

        if (age.TotalHours >= 1)
        {
            return $"({(int)age.TotalHours}h ago)";
        }

        return "(just now)";
    }
}
