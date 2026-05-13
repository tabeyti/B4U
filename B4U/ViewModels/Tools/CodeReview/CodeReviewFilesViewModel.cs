using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Models;
using B4U.Models.CodeReview;
using B4U.Services.Base;

namespace B4U.ViewModels.Tools.CodeReview;

/// <summary>
/// Sub-viewmodel for the Files Changed tab. Manages the version-pair selector,
/// file list, diff request construction, binary detection, and large-review warning state.
/// Owned by <see cref="CodeReviewDocumentViewModel"/>.
/// </summary>
public partial class CodeReviewFilesViewModel : ReactiveObject
{
    private readonly ILogger _logger;
    private readonly ICodeReviewService _codeReviewService;

    [Reactive] private int _reviewId;
    [Reactive] private bool _isLoading;
    [Reactive] private string? _errorMessage;
    [Reactive] private bool _isLimited;
    [Reactive] private CodeReviewFileChange? _selectedFile;
    [Reactive] private CodeReviewVersionPair? _activeVersionPair;
    [Reactive] private int _selectedFromVersion;
    [Reactive] private int _selectedToVersion;
    [Reactive] private VersionOption? _selectedFromOption;
    [Reactive] private VersionOption? _selectedToOption;

    [Reactive] private DiffRequest? _activeDiffRequest;
    [Reactive] private string _selectedFileLabel = string.Empty;
    [Reactive] private bool _isBinarySelected;

    public ObservableCollection<CodeReviewFileChange> Files { get; } = new();
    public ObservableCollection<VersionOption> FromVersionOptions { get; } = new();
    public ObservableCollection<VersionOption> ToVersionOptions { get; } = new();

    /// <summary>
    /// Snapshot of versions from the loaded review detail. Set by the parent document VM.
    /// </summary>
    public IReadOnlyList<CodeReviewVersion> Versions { get; private set; } = [];
    public IReadOnlyList<CodeReviewThread> Threads { get; private set; } = [];

    public CodeReviewFilesViewModel(ILogger logger, ICodeReviewService codeReviewService)
    {
        _logger = logger;
        _codeReviewService = codeReviewService;

        this.WhenAnyValue(vm => vm.SelectedFile)
            .Subscribe(OnSelectedFileChanged);
    }

    /// <summary>
    /// Initializes the file list for a loaded review. Called by the parent document VM
    /// after review detail is loaded.
    /// </summary>
    public void Initialize(int reviewId, IReadOnlyList<CodeReviewVersion> versions)
    {
        ReviewId = reviewId;
        Versions = versions;
        RebuildVersionOptions(versions);

        // Default: Base → latest
        if (versions.Count > 0)
        {
            SelectedFromVersion = 0;
            SelectedToVersion = versions[^1].VersionNumber;
            SelectedFromOption = FromVersionOptions.FirstOrDefault();
            SelectedToOption = ToVersionOptions.LastOrDefault();
        }
    }

    public void SetThreads(IReadOnlyList<CodeReviewThread> threads)
    {
        Threads = threads;
    }

    /// <summary>
    /// Loads/refreshes the file list for the currently selected version pair.
    /// </summary>
    public async Task LoadFilesAsync()
    {
        if (ReviewId <= 0 || IsLoading) return;

        IsLoading = true;
        ErrorMessage = null;

        try
        {
            int? from = SelectedFromVersion == 0 ? null : SelectedFromVersion;
            int to = SelectedToVersion;

            CodeReviewFilesResult result = await _codeReviewService
                .GetReviewFilesAsync(ReviewId, from, to);

            ActiveVersionPair = _codeReviewService.BuildVersionPair(
                Versions, SelectedFromVersion, SelectedToVersion);

            await RunOnUiThreadAsync(() =>
            {
                Files.Clear();
                foreach (CodeReviewFileChange file in result.Files)
                {
                    Files.Add(file);
                }
                IsLimited = result.Limited;
                UpdateCommentCounts(Threads);
                SelectedFile = null;
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading files for review {ReviewId}", ReviewId);
            ErrorMessage = $"Failed to load files: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [ReactiveCommand]
    private async Task SwitchVersionPairAsync()
    {
        if (SelectedFromOption != null)
            SelectedFromVersion = SelectedFromOption.VersionNumber;
        if (SelectedToOption != null)
            SelectedToVersion = SelectedToOption.VersionNumber;

        await LoadFilesAsync();
    }

    public void Reset()
    {
        ReviewId = 0;
        Files.Clear();
        FromVersionOptions.Clear();
        ToVersionOptions.Clear();
        Versions = [];
        Threads = [];
        SelectedFromVersion = 0;
        SelectedToVersion = 0;
        ActiveVersionPair = null;
        SelectedFile = null;
        SelectedFromOption = null;
        SelectedToOption = null;
        ActiveDiffRequest = null;
        SelectedFileLabel = string.Empty;
        IsBinarySelected = false;
        IsLimited = false;
        ErrorMessage = null;
    }

    /// <summary>
    /// Updates the <see cref="CodeReviewFileChange.CommentCount"/> on each file by counting
    /// threads whose <see cref="CodeReviewThread.FilePath"/> matches. Call after files are loaded
    /// and whenever threads are refreshed.
    /// </summary>
    public void UpdateCommentCounts(IReadOnlyList<CodeReviewThread> threads)
    {
        foreach (CodeReviewFileChange file in Files)
        {
            int count = 0;
            foreach (CodeReviewThread t in threads)
            {
                if (string.Equals(t.FilePath, file.DepotPath, StringComparison.OrdinalIgnoreCase))
                {
                    count += 1 + t.Replies.Count;
                }
            }
            file.CommentCount = count;
        }

        // Notify UI — replace items in-place to trigger DataTemplate re-evaluation
        for (int i = 0; i < Files.Count; i++)
        {
            Files[i] = Files[i];
        }
    }

    private void OnSelectedFileChanged(CodeReviewFileChange? file)
    {
        if (file == null)
        {
            ActiveDiffRequest = null;
            SelectedFileLabel = string.Empty;
            IsBinarySelected = false;
            return;
        }

        IsBinarySelected = file.IsBinary;
        SelectedFileLabel = $"{file.Action}  {file.RelativePath}";

        if (file.IsBinary)
        {
            ActiveDiffRequest = null;
            return;
        }

        if (ActiveVersionPair == null)
        {
            _logger.Warning("Cannot build diff request: no active version pair");
            ActiveDiffRequest = null;
            return;
        }

        ActiveDiffRequest = _codeReviewService.BuildDiffRequest(ActiveVersionPair, file);
    }

    private void RebuildVersionOptions(IReadOnlyList<CodeReviewVersion> versions)
    {
        FromVersionOptions.Clear();
        ToVersionOptions.Clear();

        // "From" options: Base (0) + all versions
        FromVersionOptions.Add(new VersionOption(0, "Base"));
        foreach (CodeReviewVersion v in versions)
        {
            string label = v.Pending
                ? $"v{v.VersionNumber} (CL {v.Change}, pending)"
                : $"v{v.VersionNumber} (CL {v.Change})";
            FromVersionOptions.Add(new VersionOption(v.VersionNumber, label));
        }

        // "To" options: all versions (no base)
        foreach (CodeReviewVersion v in versions)
        {
            string label = v.Pending
                ? $"v{v.VersionNumber} (CL {v.Change}, pending)"
                : $"v{v.VersionNumber} (CL {v.Change})";
            ToVersionOptions.Add(new VersionOption(v.VersionNumber, label));
        }
    }

    private static Task RunOnUiThreadAsync(Action action)
    {
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }
        return Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(action).GetTask();
    }
}

/// <summary>
/// Dropdown item for the version selector.
/// </summary>
public sealed class VersionOption
{
    public int VersionNumber { get; }
    public string Label { get; }

    public VersionOption(int versionNumber, string label)
    {
        VersionNumber = versionNumber;
        Label = label;
    }

    public override string ToString() => Label;
}
