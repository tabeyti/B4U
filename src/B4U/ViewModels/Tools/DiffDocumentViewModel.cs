using Dock.Model.ReactiveUI.Controls;
using B4U.Common;
using B4U.Models.CodeReview;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools.CodeReview;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Read-only diff document hosted inside the Diff tool's nested document dock.
/// </summary>
public partial class DiffDocumentViewModel : Document
{
    public const string DefaultTitle = "Diff";
    public const int DefaultNumberOfContextLines = 5;

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly IClipboardService _clipboardService;

    private Func<DiffDocumentViewModel, Task>? _openSnapshotAsync;
    private B4U.Models.DiffRequest? _lastRequest;

    [Reactive] private FileDiff _fileDiff = new();
    [Reactive] private bool _isLoading;
    [Reactive] private bool _wordWrapEnabled;
    [Reactive] private string _numberOfContextLinesValue = DefaultNumberOfContextLines.ToString();
    [Reactive] private int _numberOfContextLines;
    [Reactive] private int _fontSize = 12;
    [Reactive] private bool _canRevertSelection;
    [Reactive] private string _diffDisplayLabel = "No file selected";
    [Reactive] private string _diffDisplayTooltip = string.Empty;
    [Reactive] private string _diffDescription = "No comparison loaded";
    [Reactive] private string _diffDescriptionTooltip = string.Empty;
    [Reactive] private bool _isLivePreview;

    public string IconKey { get; set; } = AppIconKeys.ToolDiff;

    /// <summary>
    /// Comment overlay VM for review-aware diff. Null when no review context is active.
    /// </summary>
    public DiffCommentOverlayViewModel CommentOverlay { get; }

    public string[] NumContextValues => [5.ToString(), 20.ToString(), 100.ToString(), "Full"];

    /// <summary>
    /// Interaction to update diff editors. Input is the target line to scroll to (0 = scroll to home).
    /// </summary>
    public Interaction<int, bool> UpdateDiffEditorsInteraction { get; } = new();

    public Dictionary<string, FileDiff> Cache { get; } = [];

    public bool CanOpenSnapshot => !string.IsNullOrWhiteSpace(FileDiff.RightFile);

    public DiffDocumentViewModel(
        ILogger logger,
        PerforceService perforceService,
        IClipboardService clipboardService,
        INotificationService notificationService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _clipboardService = clipboardService;
        CommentOverlay = new DiffCommentOverlayViewModel(logger);

        NumberOfContextLines = DefaultNumberOfContextLines;
        Title = DefaultTitle;
        CanClose = true;
        CanFloat = false;
        CanPin = false;
        CanDockAsDocument = false;
        UpdateDiffDisplay(new FileDiff());

        this.WhenAnyValue(vm => vm.NumberOfContextLinesValue).Subscribe(num =>
        {
            if (NumberOfContextLinesValue == "Full")
            {
                NumberOfContextLines = 99999;
            }
            else if (int.TryParse(num, out int value))
            {
                NumberOfContextLines = value;
            }
            else
            {
                _logger.Error("Invalid number of context lines: {Num}", num);
                NumberOfContextLines = DefaultNumberOfContextLines;
            }

            _ = RefreshDiff();
        });

        this.WhenAnyValue(vm => vm.IsLivePreview)
            .Skip(1)
            .Subscribe(_ => UpdateDiffDisplay(FileDiff));
    }

    /// <summary>
    /// Attaches review context so the diff view shows comment indicators and a line composer.
    /// </summary>
    public void SetReviewContext(DiffReviewContext context)
    {
        CommentOverlay.SetReviewContext(context);
    }

    /// <summary>
    /// Removes review context from this diff document.
    /// </summary>
    public void ClearReviewContext()
    {
        CommentOverlay.ClearReviewContext();
    }

    /// <summary>
    /// Scrolls the diff to the document line corresponding to the given side-aware source line
    /// and expands the comment overlay for that line.
    /// </summary>
    public async Task ScrollToLineAndExpandCommentsAsync(CodeReviewLineAnchor anchor)
    {
        // Build line map from current diff text to find the document line
        string diffText = FileDiff.IsDiff2
            ? FileDiff.Text
            : FileDiff.TextWithoutFileHeaders;

        List<DiffLineMapper.MappedLine> lineMap = DiffLineMapper.BuildMap(diffText);
        int docLine = 0;
        for (int i = 0; i < lineMap.Count; i++)
        {
            bool isMatch = anchor.Side == CodeReviewLineSide.Right
                ? lineMap[i].NewLine == anchor.Line
                : lineMap[i].OldLine == anchor.Line;
            if (isMatch)
            {
                docLine = lineMap[i].DocumentLine;
                break;
            }
        }

        if (docLine > 0)
        {
            try
            {
                await UpdateDiffEditorsInteraction.Handle(docLine).ToTask();
            }
            catch (UnhandledInteractionException<int, bool>)
            {
                // View not yet attached
            }
        }

        CommentOverlay.ToggleLineComments(anchor);
    }

    /// <summary>
    /// Builds Swarm's base64-encoded JSON line context for a comment anchor.
    /// </summary>
    public string? BuildSwarmCommentContextContent(CodeReviewLineAnchor anchor)
    {
        string diffText = FileDiff.IsDiff2
            ? FileDiff.Text
            : FileDiff.TextWithoutFileHeaders;

        List<DiffLineMapper.MappedLine> lineMap = DiffLineMapper.BuildMap(diffText);
        string[] lines = SplitLines(diffText);

        int matchIndex = -1;
        for (int i = 0; i < lineMap.Count; i++)
        {
            bool isMatch = anchor.Side == CodeReviewLineSide.Right
                ? lineMap[i].NewLine == anchor.Line
                : lineMap[i].OldLine == anchor.Line;
            if (isMatch)
            {
                matchIndex = i;
                break;
            }
        }

        if (matchIndex < 0 || lines.Length == 0)
        {
            return null;
        }

        int start = Math.Max(0, matchIndex - 2);
        int end = Math.Min(lines.Length - 1, matchIndex + 2);
        List<string> contextLines = new(end - start + 1);
        for (int i = start; i <= end; i++)
        {
            contextLines.Add(lines[i]);
        }

        string json = JsonSerializer.Serialize(contextLines);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    public void SetOpenSnapshotAction(Func<DiffDocumentViewModel, Task> openSnapshotAsync)
    {
        _openSnapshotAsync = openSnapshotAsync;
        this.RaisePropertyChanged(nameof(CanOpenSnapshot));
    }

    public void ApplyDisplayPreferencesFrom(DiffDocumentViewModel source)
    {
        WordWrapEnabled = source.WordWrapEnabled;
        NumberOfContextLinesValue = source.NumberOfContextLinesValue;
        FontSize = source.FontSize;
    }

    public async Task ProcessDiffRequestAsync(B4U.Models.DiffRequest request)
    {
        _lastRequest = request;
        DiffDescription = B4U.Models.DiffRequest.NormalizeDescription(
            request.Description,
            BuildFallbackDescription(request));
        DiffDescriptionTooltip = BuildDescriptionTooltip(request);

        switch (request.Type)
        {
            case B4U.Models.DiffRequestType.SubmittedChange:
                if (!string.IsNullOrWhiteSpace(request.ChangeNumber))
                {
                    await Update(request.DepotFile, request.ChangeNumber);
                }
                break;

            case B4U.Models.DiffRequestType.PendingFile:
                if (request.IsShelved && !string.IsNullOrWhiteSpace(request.ChangeNumber))
                {
                    await LoadDiffFromShelvedFileAsync(request.DepotFile, request.ChangeNumber, request.Action);
                }
                else
                {
                    await LoadDiffFromPendingGridAsync(request.DepotFile, request.Action);
                }
                break;

            case B4U.Models.DiffRequestType.Explicit:
                if (!string.IsNullOrWhiteSpace(request.LeftSpec) && !string.IsNullOrWhiteSpace(request.RightSpec))
                {
                    await LoadExplicitDiffAsync(request.LeftSpec, request.RightSpec);
                }
                break;

            case B4U.Models.DiffRequestType.WorkspaceAgainstSpec:
                if (!string.IsNullOrWhiteSpace(request.WorkspaceSpec))
                {
                    await LoadDiffFromWorkspaceSpecAsync(request.WorkspaceSpec);
                }
                break;
        }
    }

    private async Task LoadExplicitDiffAsync(string leftSpec, string rightSpec)
    {
        try
        {
            IsLoading = true;
            IReadOnlyList<FileDiff> diffs = await _perforceService.Diff2Async(leftSpec, rightSpec, NumberOfContextLines);
            FileDiff? diff = diffs.FirstOrDefault();
            if (diff == null)
            {
                // Files are identical so show an informational message instead of error
                FileDiff identicalDiff = new()
                {
                    Extension = PerforceService.GetDepotExtension(rightSpec),
                    LeftFile = leftSpec,
                    RightFile = rightSpec,
                    Text = "(Files are identical)",
                    NumContextLines = NumberOfContextLines,
                    IsDiff2 = true
                };
                await Update(identicalDiff);
                _ = _notificationService.NotifyInfo("The files are identical.", "No Changes");
                return;
            }

            await Update(diff);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadDiffFromPendingGridAsync(string depotFile, string? action = null)
    {
        try
        {
            IsLoading = true;

            if (string.Equals(action, "add", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(action, "branch", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(action, "move/add", StringComparison.OrdinalIgnoreCase))
            {
                await LoadAddedFileAsDiffAsync(depotFile);
                return;
            }

            IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatAsync(depotFile);
            FStatRecord? record = fstats.FirstOrDefault();
            if (record?.HaveRev > 0)
            {
                string haveSpec = $"{depotFile}#{record.HaveRev}";
                DiffDescription = $"{FormatSpecForHeader(haveSpec)} vs workspace";
                DiffDescriptionTooltip = $"{haveSpec} vs workspace";
            }

            IReadOnlyList<FileDiff> diffs = await _perforceService.DiffAsync(depotFile, NumberOfContextLines);
            FileDiff? diff = diffs.FirstOrDefault();
            if (diff == null)
            {
                _ = _notificationService.NotifyError("No diff found for the selected file.", "Diff Error");
                return;
            }

            await Update(diff);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadDiffFromWorkspaceSpecAsync(string workspaceSpec)
    {
        try
        {
            IsLoading = true;
            IReadOnlyList<FileDiff> diffs = await _perforceService.DiffAsync(workspaceSpec, NumberOfContextLines);
            FileDiff? diff = diffs.FirstOrDefault();
            if (diff == null)
            {
                _ = _notificationService.NotifyInfo("Files are identical - no differences found.", "No Changes");
                return;
            }

            await Update(diff);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadDiffFromShelvedFileAsync(string depotFile, string changeId, string? action = null)
    {
        try
        {
            IsLoading = true;

            if (string.Equals(action, "add", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(action, "branch", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(action, "move/add", StringComparison.OrdinalIgnoreCase))
            {
                await LoadShelvedAddedFileAsDiffAsync(depotFile, changeId);
                return;
            }

            IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatShelvedAsync(depotFile, changeId);
            FStatRecord? record = fstats.FirstOrDefault();

            // For shelved files, use Rev (the base revision the shelve is based on),
            // falling back to HaveRev, then HeadRev, then 1
            int baseRevNum = record?.Rev > 0 ? record.Rev 
                           : record?.HaveRev > 0 ? record.HaveRev 
                           : record?.HeadRev > 0 ? record.HeadRev 
                           : 1;
            string leftSpec = $"{depotFile}#{baseRevNum}";
            string rightSpec = $"{depotFile}@={changeId}";
            DiffDescription = $"{FormatSpecForHeader(leftSpec)} vs {FormatSpecForHeader(rightSpec)}";
            DiffDescriptionTooltip = $"{leftSpec} vs {rightSpec}";

            IReadOnlyList<FileDiff> diffs = await _perforceService.Diff2Async(leftSpec, rightSpec, NumberOfContextLines);
            FileDiff? diff = diffs.FirstOrDefault();
            if (diff == null)
            {
                // Files are identical - show an informational message instead of error
                FileDiff identicalDiff = new()
                {
                    Extension = PerforceService.GetDepotExtension(depotFile),
                    LeftFile = leftSpec,
                    RightFile = rightSpec,
                    Text = "(Files are identical)",
                    NumContextLines = NumberOfContextLines,
                    IsDiff2 = true
                };
                await Update(identicalDiff);
                _ = _notificationService.NotifyInfo("The shelved file is identical to the base revision.", "No Changes");
                return;
            }

            await Update(diff);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading shelved file diff: {DepotFile}@={ChangeId}", depotFile, changeId);
            _ = _notificationService.NotifyError("Failed to load shelved file diff.", "Diff Error");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadShelvedAddedFileAsDiffAsync(string depotFile, string changeId)
    {
        try
        {
            string shelvedSpec = $"{depotFile}@={changeId}";
            string? fileContent = await _perforceService.PrintToStringAsync(shelvedSpec);

            if (string.IsNullOrEmpty(fileContent))
            {
                _ = _notificationService.NotifyError("Unable to retrieve shelved file content.", "Diff Error");
                return;
            }

            string[] lines = fileContent.Replace("\r\n", "\n").Split('\n');
            List<string> addedLines = lines.Select(line => $"+{line}").ToList();
            string diffText = $"@@ -0,0 +1,{lines.Length} @@\n{string.Join("\n", addedLines)}";

            FileDiff diff = new()
            {
                Extension = PerforceService.GetDepotExtension(depotFile),
                LeftFile = string.Empty,
                RightFile = shelvedSpec,
                Text = diffText,
                NumContextLines = NumberOfContextLines,
                IsDiff2 = true
            };

            await Update(diff);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading shelved added file as diff: {DepotFile}@={ChangeId}", depotFile, changeId);
            _ = _notificationService.NotifyError("Failed to load shelved added file.", "Diff Error");
        }
    }

    private async Task LoadAddedFileAsDiffAsync(string depotFile)
    {
        try
        {
            IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatAsync(depotFile);
            FStatRecord? record = fstats.FirstOrDefault();
            if (record == null || string.IsNullOrEmpty(record.Path))
            {
                _ = _notificationService.NotifyError("Unable to resolve local file path for added file.", "Diff Error");
                return;
            }

            string fileContent;
            try
            {
                fileContent = await File.ReadAllTextAsync(record.Path);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to read local file for added file diff: {Path}", record.Path);
                _ = _notificationService.NotifyError("Failed to read local file.", "Diff Error");
                return;
            }

            string[] lines = fileContent.Replace("\r\n", "\n").Split('\n');
            List<string> addedLines = lines.Select(line => $"+{line}").ToList();
            string diffText = $"@@ -0,0 +1,{lines.Length} @@\n{string.Join("\n", addedLines)}";

            FileDiff diff = new()
            {
                Extension = PerforceService.GetDepotExtension(depotFile),
                LeftFile = string.Empty,
                RightFile = depotFile,
                Text = diffText,
                NumContextLines = NumberOfContextLines,
                IsDiff2 = false
            };

            await Update(diff);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading added file as diff: {DepotFile}", depotFile);
            _ = _notificationService.NotifyError("Failed to load added file.", "Diff Error");
        }
    }

    [ReactiveCommand]
    private async Task CopyDiffText()
    {
        string displayedText = FileDiff.IsDiff2
            ? FileDiff.Text
            : FileDiff.TextWithoutFileHeaders;
        string visibleText = DiffDisplayTextBuilder.Build(displayedText, 0, displayedText.Length);
        await _clipboardService.SetTextAsync(visibleText);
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
    private async Task RefreshDiff()
    {
        if (string.IsNullOrEmpty(FileDiff.RightFile))
        {
            return;
        }

        IsLoading = true;

        try
        {
            // If we have a stored request (e.g., for shelved files), re-process it
            if (_lastRequest != null)
            {
                await ProcessDiffRequestAsync(_lastRequest);
                return;
            }

            // Fallback for diffs loaded without a DiffRequest (e.g., from cache or direct Update calls)
            if (string.IsNullOrEmpty(FileDiff.LeftFile))
            {
                await LoadAddedFileAsDiffAsync(FileDiff.RightFile);
                return;
            }

            FileDiff? diff = FileDiff.IsDiff2
                ? (await _perforceService.Diff2Async(FileDiff.LeftFile, FileDiff.RightFile, NumberOfContextLines)).FirstOrDefault()
                : (await _perforceService.DiffAsync(FileDiff.RightFile, NumberOfContextLines)).FirstOrDefault();

            if (diff == null)
            {
                _ = _notificationService.NotifyError("Could not retrieve diff information.", "Diff Error");
                return;
            }

            FileDiff = diff;
            await Update(FileDiff);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task Update(string file, string change)
    {
        string key = $"{file}|{change}";

        if (!Cache.TryGetValue(key, out FileDiff? diff) || diff.NumContextLines != NumberOfContextLines)
        {
            try
            {
                IsLoading = true;
                var fileLog = await _perforceService.FileLogAsync($"{file}@{change}", 2);
                if (fileLog == null || fileLog.Changes.Count < 1)
                {
                    _ = _notificationService.NotifyError("Unable to retrieve file log for diff.");
                    return;
                }

                if (fileLog.Changes.Count == 1)
                {
                    string rightSpec = $"{fileLog.DepotFile}@{fileLog.Changes[0]}";
                    DiffDescription = $"empty vs {FormatSpecForHeader(rightSpec)}";
                    DiffDescriptionTooltip = $"empty vs {rightSpec}";
                    diff = new FileDiff
                    {
                        Extension = PerforceService.GetDepotExtension(file),
                        LeftFile = file,
                        RightFile = file
                    };

                    string fileContent = await _perforceService.PrintAsync(file);
                    List<string> lines = fileContent.Split('\n').Select(line => $"+{line.Trim()}").ToList();
                    diff.Text = $"@@ -1,{lines.Count} +1,{lines.Count} @@\n{string.Join("\n", lines)}";
                }
                else
                {
                    long newerChange = fileLog.Changes[0];
                    long olderChange = fileLog.Changes[1];
                    if (olderChange > newerChange)
                    {
                        (olderChange, newerChange) = (newerChange, olderChange);
                    }

                    string leftSpec = $"{fileLog.DepotFile}@{olderChange}";
                    string rightSpec = $"{fileLog.DepotFile}@{newerChange}";
                    DiffDescription = $"{FormatSpecForHeader(leftSpec)} vs {FormatSpecForHeader(rightSpec)}";
                    DiffDescriptionTooltip = $"{leftSpec} vs {rightSpec}";
                    diff = (await _perforceService.Diff2Async(
                        leftSpec,
                        rightSpec,
                        NumberOfContextLines)).FirstOrDefault();
                }

                if (diff == null)
                {
                    _ = _notificationService.NotifyError("Could not retrieve diff information.", "Diff Error");
                    return;
                }

                Cache[key] = diff;
            }
            catch
            {
                IsLoading = false;
            }
        }

        if (diff == null)
        {
            return;
        }

        await Update(diff);
    }

    public async Task Update(FileDiff diff, int scrollToLine = 0, string? description = null, string? descriptionTooltip = null)
    {
        IsLoading = true;
        FileDiff = diff;
        UpdateDiffDisplay(FileDiff);
        if (!string.IsNullOrWhiteSpace(description))
        {
            DiffDescription = description.Trim();
            DiffDescriptionTooltip = string.IsNullOrWhiteSpace(descriptionTooltip)
                ? BuildFallbackTooltip(diff)
                : descriptionTooltip.Trim();
        }
        else if (_lastRequest == null)
        {
            DiffDescription = BuildFallbackDescription(diff);
            DiffDescriptionTooltip = BuildFallbackTooltip(diff);
        }

        this.RaisePropertyChanged(nameof(CanOpenSnapshot));

        // Retry the interaction a few times to allow the View to activate and register its handler.
        // This is necessary when the document is newly created and the View hasn't attached yet.
        const int maxRetries = 10;
        const int retryDelayMs = 50;
        
        for (int attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                await UpdateDiffEditorsInteraction.Handle(scrollToLine).ToTask();
                break; // Success
            }
            catch (UnhandledInteractionException<int, bool>)
            {
                if (attempt < maxRetries - 1)
                {
                    await Task.Delay(retryDelayMs);
                }
            }
        }
        
        CanRevertSelection = !FileDiff.IsDiff2;
        IsLoading = false;
    }

    public async Task RunRevertSelectionAsync(int startDocLine, int endDocLine)
    {
        string diagnosticId = Guid.NewGuid().ToString("N")[..8];

        try
        {
            if (string.IsNullOrWhiteSpace(FileDiff.RightFile) || string.IsNullOrEmpty(FileDiff.Text))
            {
                _logger.Debug(
                    "RevertSelection {DiagnosticId}: skipped because no active diff. RightFile={RightFile}, TextLength={TextLength}",
                    diagnosticId,
                    FileDiff.RightFile,
                    FileDiff.Text?.Length ?? 0);
                return;
            }

            IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatAsync(FileDiff.RightFile);
            FStatRecord? record = fstats.FirstOrDefault();
            if (record == null || string.IsNullOrEmpty(record.ClientFile) || string.IsNullOrEmpty(record.DepotFile))
            {
                _ = _notificationService.NotifyError("Unable to resolve file metadata for revert.");
                return;
            }

            if (IsBinary(record))
            {
                _ = _notificationService.NotifyInfo("Revert selection is disabled for binary files.");
                return;
            }

            FileDiff planningDiff = DiffSelectionReverter.CreatePlanningDiff(FileDiff);
            (int startDocLine, int endDocLine) inputSelection = (startDocLine, endDocLine);
            (int startDocLine, int endDocLine) selection = inputSelection;

            FileDiff? freshDiff = null;
            if (!string.IsNullOrWhiteSpace(planningDiff.LeftFile))
            {
                freshDiff = (await _perforceService.DiffAsync(record.Path, NumberOfContextLines)).FirstOrDefault();
                if (!DiffMatchesDisplayed(planningDiff, freshDiff, out string staleReason))
                {
                    _logger.Warning(
                        "RevertSelection {DiagnosticId}: blocked stale diff. {Reason}. DisplayedDiffLines={DisplayedLines}, FreshDiffLines={FreshLines}",
                        diagnosticId,
                        staleReason,
                        CountLines(planningDiff.Text),
                        freshDiff == null ? 0 : CountLines(DiffSelectionReverter.CreatePlanningDiff(freshDiff).Text));
                    _ = _notificationService.NotifyWarning($"The file changed since this diff was loaded. Refresh the diff and try again. Debug id: {diagnosticId}.");
                    return;
                }
            }

            bool requiresBaseContent = DiffSelectionReverter.SelectionRequiresBaseContent(planningDiff, selection);
            string[] baseLines = [];

            if (requiresBaseContent)
            {
                if (record.HaveRev <= 0)
                {
                    _ = _notificationService.NotifyError("Unable to resolve a base revision for the selected removed lines.");
                    return;
                }

                string baseSpec = $"{record.DepotFile}#{record.HaveRev}";
                // PrintToStringAsync uses p4 print -q; raw PrintAsync includes a depot header line
                // that would shift base line numbers by one and restore the wrong old line.
                string? baseContent = await _perforceService.PrintToStringAsync(baseSpec);
                if (string.IsNullOrEmpty(baseContent))
                {
                    _ = _notificationService.NotifyError("Failed to fetch base content.");
                    return;
                }

                baseLines = SplitLines(baseContent);
            }

            string currentText;
            Encoding currentEncoding;
            try
            {
                (currentText, currentEncoding) = ReadAllTextWithEncoding(record.Path);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed reading local file");
                _ = _notificationService.NotifyError("Failed to read local file.");
                return;
            }

            string eol = DetectEol(currentText);
            string[] currentLines = SplitLines(currentText);

            List<DiffSelectionReverter.TextEdit> edits = DiffSelectionReverter.PlanRevert(planningDiff, selection, baseLines, currentLines);
            string plannedDiagnostics = BuildRevertSelectionDiagnostics(
                diagnosticId,
                inputSelection,
                selection,
                requiresBaseContent,
                record,
                planningDiff,
                baseLines,
                currentLines,
                edits,
                updatedLines: null,
                refreshedDiff: null);
            _logger.Information("RevertSelection diagnostics {DiagnosticId} before write:{NewLine}{Diagnostics}",
                diagnosticId,
                Environment.NewLine,
                plannedDiagnostics);

            if (edits.Count == 0)
            {
                _ = _notificationService.NotifyInfo($"No applicable changes in selection. Debug id: {diagnosticId}.");
                return;
            }

            IReadOnlyList<string> updated = DiffSelectionReverter.ApplyEdits(currentLines, edits);
            string newText = string.Join(eol, updated);

            try
            {
                File.WriteAllText(record.Path, newText, currentEncoding);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed writing local file");
                _ = _notificationService.NotifyError("Failed to write local file.");
                return;
            }

            IReadOnlyList<FileDiff> diffResult = await _perforceService.DiffAsync(record.Path, NumberOfContextLines);
            FileDiff? refreshed = diffResult.FirstOrDefault();
            if (refreshed != null)
            {
                await Update(refreshed, startDocLine);
            }

            string completedDiagnostics = BuildRevertSelectionDiagnostics(
                diagnosticId,
                inputSelection,
                selection,
                requiresBaseContent,
                record,
                planningDiff,
                baseLines,
                currentLines,
                edits,
                updated,
                refreshed);
            _logger.Information("RevertSelection diagnostics {DiagnosticId} after write:{NewLine}{Diagnostics}",
                diagnosticId,
                Environment.NewLine,
                completedDiagnostics);

            _ = _notificationService.NotifySuccess($"Selection reverted. Debug id: {diagnosticId}.");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error during revert selection. Debug id: {DiagnosticId}", diagnosticId);
            _ = _notificationService.NotifyError($"Revert selection failed. Debug id: {diagnosticId}.");
        }
    }

    public void Reset()
    {
        Cache.Clear();
        FileDiff = new FileDiff();
        UpdateDiffDisplay(FileDiff);
        DiffDescription = "No comparison loaded";
        DiffDescriptionTooltip = string.Empty;
        CanRevertSelection = false;
        IsLoading = false;
        this.RaisePropertyChanged(nameof(CanOpenSnapshot));
    }

    private static string DetectEol(string text) => text.Contains("\r\n") ? "\r\n" : "\n";

    private static string[] SplitLines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n', StringSplitOptions.None);

    private static (string Text, Encoding Encoding) ReadAllTextWithEncoding(string path)
    {
        using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        string text = reader.ReadToEnd();
        return (text, reader.CurrentEncoding);
    }

    private static bool DiffMatchesDisplayed(FileDiff displayedPlanningDiff, FileDiff? freshDiff, out string reason)
    {
        if (freshDiff == null)
        {
            reason = "Fresh diff returned no file diff";
            return false;
        }

        string displayedText = NormalizeDiffText(displayedPlanningDiff.Text);
        string freshText = NormalizeDiffText(DiffSelectionReverter.CreatePlanningDiff(freshDiff).Text);
        if (string.Equals(displayedText, freshText, StringComparison.Ordinal))
        {
            reason = "Diffs match";
            return true;
        }

        int firstDifferentLine = FindFirstDifferentLine(displayedText, freshText);
        reason = $"Displayed diff does not match fresh diff at normalized line {firstDifferentLine}";
        return false;
    }

    private static string NormalizeDiffText(string text)
    {
        return text.Replace("\r\n", "\n").TrimEnd('\n');
    }

    private static int FindFirstDifferentLine(string left, string right)
    {
        string[] leftLines = SplitLines(left);
        string[] rightLines = SplitLines(right);
        int count = Math.Min(leftLines.Length, rightLines.Length);
        for (int i = 0; i < count; i++)
        {
            if (!string.Equals(leftLines[i], rightLines[i], StringComparison.Ordinal))
            {
                return i + 1;
            }
        }

        return count + 1;
    }

    private static string BuildRevertSelectionDiagnostics(
        string diagnosticId,
        (int startDocLine, int endDocLine) inputSelection,
        (int startDocLine, int endDocLine) finalSelection,
        bool requiresBaseContent,
        FStatRecord record,
        FileDiff planningDiff,
        string[] baseLines,
        string[] currentLines,
        IReadOnlyList<DiffSelectionReverter.TextEdit> edits,
        IReadOnlyList<string>? updatedLines,
        FileDiff? refreshedDiff)
    {
        var builder = new StringBuilder(4096);
        builder.AppendLine($"id={diagnosticId}");
        builder.AppendLine($"inputSelection={FormatRange(inputSelection)} finalSelection={FormatRange(finalSelection)} selectionMode=exact");
        builder.AppendLine($"requiresBaseContent={requiresBaseContent} editCount={edits.Count}");
        builder.AppendLine($"diff: isDiff2={planningDiff.IsDiff2} left='{planningDiff.LeftFile}' right='{planningDiff.RightFile}' lines={CountLines(planningDiff.Text)} chars={planningDiff.Text.Length}");
        builder.AppendLine($"fstat: depot='{record.DepotFile}' client='{record.ClientFile}' path='{record.Path}' action='{record.Action}' change='{record.Change}' haveRev={record.HaveRev} rev={record.Rev} headRev={record.HeadRev} headType='{record.HeadType}'");
        builder.AppendLine($"files: baseLines={baseLines.Length} currentLines={currentLines.Length} updatedLines={(updatedLines?.Count.ToString() ?? "<not-applied>")}");

        AppendDiffWindow(builder, "diff window around input selection", planningDiff.Text, inputSelection, finalSelection);
        if (inputSelection != finalSelection)
        {
            AppendDiffWindow(builder, "diff window around expanded selection", planningDiff.Text, finalSelection, finalSelection);
        }

        builder.AppendLine("planned edits:");
        if (edits.Count == 0)
        {
            builder.AppendLine("  <none>");
        }

        for (int i = 0; i < edits.Count; i++)
        {
            DiffSelectionReverter.TextEdit edit = edits[i];
            int removeCount = edit.EndLineInclusive >= edit.StartLine
                ? edit.EndLineInclusive - edit.StartLine + 1
                : 0;

            builder.AppendLine($"  edit[{i}]: currentStart={edit.StartLine} currentEndInclusive={edit.EndLineInclusive} removeCount={removeCount} replacementCount={edit.Replacement.Count}");
            AppendLineList(builder, "    replacement", edit.Replacement);
            AppendFileWindow(builder, $"    current before edit[{i}]", currentLines, edit.StartLine, edit.EndLineInclusive);
            if (updatedLines != null)
            {
                AppendFileWindow(builder, $"    current after edit[{i}]", updatedLines, edit.StartLine, Math.Max(edit.StartLine, edit.StartLine + edit.Replacement.Count - 1));
            }
        }

        if (refreshedDiff != null)
        {
            builder.AppendLine($"refreshed diff: isDiff2={refreshedDiff.IsDiff2} left='{refreshedDiff.LeftFile}' right='{refreshedDiff.RightFile}' lines={CountLines(refreshedDiff.Text)} chars={refreshedDiff.Text.Length}");
            AppendDiffWindow(builder, "refreshed diff window around original input", refreshedDiff.IsDiff2 ? refreshedDiff.Text : refreshedDiff.TextWithoutFileHeaders, inputSelection, inputSelection);
        }
        else
        {
            builder.AppendLine("refreshed diff: <not available>");
        }

        return builder.ToString();
    }

    private static void AppendDiffWindow(
        StringBuilder builder,
        string title,
        string diffText,
        (int startDocLine, int endDocLine) focus,
        (int startDocLine, int endDocLine) selected)
    {
        List<DiffLineMapper.MappedLine> map = DiffLineMapper.BuildMap(diffText);
        string[] lines = SplitLines(diffText);
        int start = Math.Max(1, Math.Min(focus.startDocLine, focus.endDocLine) - 4);
        int end = Math.Min(lines.Length, Math.Max(focus.startDocLine, focus.endDocLine) + 4);

        builder.AppendLine($"{title}: lines {start}..{end}");
        for (int docLine = start; docLine <= end; docLine++)
        {
            DiffLineMapper.MappedLine mapped = map.FirstOrDefault(m => m.DocumentLine == docLine);
            bool inSelection = docLine >= Math.Min(selected.startDocLine, selected.endDocLine)
                && docLine <= Math.Max(selected.startDocLine, selected.endDocLine);
            string marker = mapped.Marker == '\0' ? "0" : mapped.Marker.ToString();
            string text = docLine - 1 < lines.Length ? lines[docLine - 1] : string.Empty;
            builder.AppendLine($"  {(inSelection ? ">" : " ")} doc={docLine} marker={marker} old={FormatNullable(mapped.OldLine)} new={FormatNullable(mapped.NewLine)} text='{Clip(text)}'");
        }
    }

    private static void AppendFileWindow(StringBuilder builder, string title, IReadOnlyList<string> lines, int startLine, int endLineInclusive)
    {
        int focusStart = Math.Max(1, Math.Min(startLine, Math.Max(startLine, endLineInclusive)));
        int focusEnd = Math.Max(focusStart, Math.Max(startLine, endLineInclusive));
        int start = Math.Max(1, focusStart - 3);
        int end = Math.Min(lines.Count, focusEnd + 3);

        builder.AppendLine($"{title}: lines {start}..{end}");
        for (int line = start; line <= end; line++)
        {
            bool inRange = line >= focusStart && line <= focusEnd;
            builder.AppendLine($"      {(inRange ? ">" : " ")} {line}: '{Clip(lines[line - 1])}'");
        }
    }

    private static void AppendLineList(StringBuilder builder, string title, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            builder.AppendLine($"{title}: <empty>");
            return;
        }

        builder.AppendLine($"{title}:");
        for (int i = 0; i < lines.Count; i++)
        {
            builder.AppendLine($"      [{i}] '{Clip(lines[i])}'");
        }
    }

    private static string FormatRange((int startDocLine, int endDocLine) range) => $"{range.startDocLine}..{range.endDocLine}";

    private static string FormatNullable(int? value) => value.HasValue ? value.Value.ToString() : "-";

    private static int CountLines(string text) => string.IsNullOrEmpty(text) ? 0 : SplitLines(text).Length;

    private static string Clip(string value)
    {
        const int maxLength = 240;
        string escaped = value.Replace("\t", "\\t").Replace("\r", "\\r").Replace("\n", "\\n");
        return escaped.Length <= maxLength ? escaped : escaped[..maxLength] + "...";
    }

    private bool IsBinary(FStatRecord rec)
    {
        return rec.HeadType != null && rec.HeadType.StartsWith("binary", StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateDiffDisplay(FileDiff diff)
    {
        string titlePrefix = IsLivePreview ? "Preview" : DefaultTitle;
        string left = diff.LeftFile ?? string.Empty;
        string right = diff.RightFile ?? string.Empty;

        if (string.IsNullOrWhiteSpace(left) && string.IsNullOrWhiteSpace(right))
        {
            DiffDisplayLabel = "No file selected";
            DiffDisplayTooltip = string.Empty;
            Title = IsLivePreview ? "Preview" : DefaultTitle;
            return;
        }

        string leftDisplay = FormatSpecForDisplay(left);
        string rightDisplay = FormatSpecForDisplay(right);

        if (string.IsNullOrWhiteSpace(leftDisplay))
        {
            DiffDisplayLabel = rightDisplay;
            DiffDisplayTooltip = right;
            Title = $"{titlePrefix}: {rightDisplay}";
            return;
        }

        if (string.IsNullOrWhiteSpace(rightDisplay))
        {
            DiffDisplayLabel = leftDisplay;
            DiffDisplayTooltip = left;
            Title = $"{titlePrefix}: {leftDisplay}";
            return;
        }

        if (string.Equals(left, right, StringComparison.OrdinalIgnoreCase))
        {
            DiffDisplayLabel = rightDisplay;
            DiffDisplayTooltip = right;
            Title = $"{titlePrefix}: {rightDisplay}";
            return;
        }

        DiffDisplayLabel = $"{leftDisplay} <-> {rightDisplay}";
        DiffDisplayTooltip = $"{left} <-> {right}";
        Title = $"{titlePrefix}: {rightDisplay}";
    }

    private static string BuildFallbackDescription(B4U.Models.DiffRequest request)
    {
        return request.Type switch
        {
            B4U.Models.DiffRequestType.SubmittedChange when !string.IsNullOrWhiteSpace(request.ChangeNumber)
                => $"{FormatSpecForHeader(request.DepotFile)} @prev vs @{request.ChangeNumber}",
            B4U.Models.DiffRequestType.PendingFile when request.IsShelved && !string.IsNullOrWhiteSpace(request.ChangeNumber)
                => $"{FormatSpecForHeader(request.DepotFile)} #base vs shelf @={request.ChangeNumber}",
            B4U.Models.DiffRequestType.PendingFile
                => $"{FormatSpecForHeader(request.DepotFile)} #have vs workspace",
            B4U.Models.DiffRequestType.Explicit when !string.IsNullOrWhiteSpace(request.LeftSpec) && !string.IsNullOrWhiteSpace(request.RightSpec)
                => $"{FormatSpecForHeader(request.LeftSpec)} vs {FormatSpecForHeader(request.RightSpec)}",
            B4U.Models.DiffRequestType.WorkspaceAgainstSpec when !string.IsNullOrWhiteSpace(request.WorkspaceSpec)
                => $"{FormatSpecForHeader(request.WorkspaceSpec)} vs workspace",
            _ => "Diff comparison"
        };
    }

    private static string BuildDescriptionTooltip(B4U.Models.DiffRequest request)
    {
        return request.Type switch
        {
            B4U.Models.DiffRequestType.SubmittedChange when !string.IsNullOrWhiteSpace(request.ChangeNumber)
                => $"{request.DepotFile}@previous vs {request.DepotFile}@{request.ChangeNumber}",
            B4U.Models.DiffRequestType.PendingFile when request.IsShelved && !string.IsNullOrWhiteSpace(request.ChangeNumber)
                => $"{request.DepotFile} base revision vs {request.DepotFile}@={request.ChangeNumber}",
            B4U.Models.DiffRequestType.PendingFile
                => $"{request.DepotFile}#have vs workspace",
            B4U.Models.DiffRequestType.Explicit when !string.IsNullOrWhiteSpace(request.LeftSpec) && !string.IsNullOrWhiteSpace(request.RightSpec)
                => $"{request.LeftSpec} vs {request.RightSpec}",
            B4U.Models.DiffRequestType.WorkspaceAgainstSpec when !string.IsNullOrWhiteSpace(request.WorkspaceSpec)
                => $"{request.WorkspaceSpec} vs workspace",
            _ => string.Empty
        };
    }

    private static string BuildFallbackDescription(FileDiff diff)
    {
        string left = diff.LeftFile ?? string.Empty;
        string right = diff.RightFile ?? string.Empty;

        if (string.IsNullOrWhiteSpace(left) && string.IsNullOrWhiteSpace(right))
        {
            return "No comparison loaded";
        }

        if (string.IsNullOrWhiteSpace(left))
        {
            return $"empty vs {FormatSpecForHeader(right)}";
        }

        if (string.IsNullOrWhiteSpace(right))
        {
            return FormatSpecForHeader(left);
        }

        if (diff.IsDiff2)
        {
            return $"{FormatSpecForHeader(left)} vs {FormatSpecForHeader(right)}";
        }

        return $"{FormatSpecForHeader(left)} vs workspace";
    }

    private static string BuildFallbackTooltip(FileDiff diff)
    {
        string left = diff.LeftFile ?? string.Empty;
        string right = diff.RightFile ?? string.Empty;

        if (string.IsNullOrWhiteSpace(left) && string.IsNullOrWhiteSpace(right))
        {
            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(left))
        {
            return $"empty vs {right}";
        }

        if (string.IsNullOrWhiteSpace(right))
        {
            return left;
        }

        return diff.IsDiff2
            ? $"{left} vs {right}"
            : $"{left} vs workspace";
    }

    private static string FormatSpecForHeader(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            return string.Empty;
        }

        string normalized = spec.Replace('\\', '/');
        int specifierIndex = normalized.IndexOfAny(['#', '@']);
        string path = specifierIndex > 0 ? normalized[..specifierIndex] : normalized;
        int lastSlash = path.LastIndexOf('/');
        string fileName = lastSlash >= 0 && lastSlash < path.Length - 1
            ? path[(lastSlash + 1)..]
            : path;

        if (specifierIndex < 0 || specifierIndex >= normalized.Length - 1)
        {
            return fileName;
        }

        string suffix = normalized[specifierIndex..];
        return suffix.StartsWith("@=", StringComparison.Ordinal)
            ? $"{fileName} shelf {suffix}"
            : $"{fileName}{suffix}";
    }

    private static string FormatSpecForDisplay(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            return string.Empty;
        }

        string normalized = spec.Replace('\\', '/');
        int lastSlash = normalized.LastIndexOf('/');
        if (lastSlash >= 0 && lastSlash < normalized.Length - 1)
        {
            return normalized[(lastSlash + 1)..];
        }

        return normalized;
    }

    internal bool MatchesRequest(B4U.Models.DiffRequest request)
    {
        if (_lastRequest != null &&
            string.Equals(BuildRequestIdentity(_lastRequest), BuildRequestIdentity(request), StringComparison.Ordinal))
        {
            return true;
        }

        return TryBuildComparableDiffIdentity(request, out string? requestIdentity)
            && string.Equals(requestIdentity, BuildComparableDiffIdentity(FileDiff), StringComparison.Ordinal);
    }

    internal bool MatchesDiff(FileDiff diff)
    {
        return string.Equals(BuildComparableDiffIdentity(FileDiff), BuildComparableDiffIdentity(diff), StringComparison.Ordinal);
    }

    internal static string BuildRequestIdentity(B4U.Models.DiffRequest request)
    {
        return string.Join("|",
            request.Type.ToString(),
            request.DepotFile ?? string.Empty,
            request.ChangeNumber ?? string.Empty,
            request.LeftSpec ?? string.Empty,
            request.RightSpec ?? string.Empty,
            request.WorkspaceSpec ?? string.Empty,
            request.Action ?? string.Empty,
            request.IsShelved ? "1" : "0",
            request.Description ?? string.Empty);
    }

    internal static string BuildComparableDiffIdentity(FileDiff diff)
    {
        return string.Join("|",
            diff.LeftFile ?? string.Empty,
            diff.RightFile ?? string.Empty,
            diff.IsDiff2 ? "1" : "0");
    }

    internal static bool TryBuildComparableDiffIdentity(B4U.Models.DiffRequest request, out string? identity)
    {
        identity = null;

        if (request.Type != B4U.Models.DiffRequestType.Explicit)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.LeftSpec) || string.IsNullOrWhiteSpace(request.RightSpec))
        {
            return false;
        }

        identity = string.Join("|",
            request.LeftSpec,
            request.RightSpec,
            "1");
        return true;
    }
}
