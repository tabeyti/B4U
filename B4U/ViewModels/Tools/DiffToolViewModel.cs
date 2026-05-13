using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using B4U.Common;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Dockable host for the diff workspace. It owns a nested document dock with a live preview
/// document plus closable snapshot documents.
/// </summary>
public partial class DiffToolViewModel : ToolViewModelBase
{
    public const string DefaultTitle = "Diff";
    private const string LivePreviewDocumentId = "DiffPreview";
    private const string DiffDocumentsDockGroup = "DiffDocuments";

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;

    private Factory? _documentFactory;
    private DockFactory? _dockFactory;
    private DiffRequest? _pendingRequest;
    private bool _hasPendingRequest;
    private DiffDocumentViewModel? _livePreviewDocument;

    /// <summary>
    /// The live preview document, if initialized.
    /// </summary>
    public DiffDocumentViewModel? PreviewDocument => _livePreviewDocument;

    private IRootDock? _documentLayout;
    private IDocumentDock? _documentDock;

    public DiffToolViewModel(
        ILogger logger,
        PerforceService perforceService,
        IClipboardService clipboardService,
        INotificationService notificationService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _clipboardService = clipboardService;
        _notificationService = notificationService;

        IconKey = AppIconKeys.ToolDiff;
        Title = DefaultTitle;
        CanClose = true;
        CanFloat = true;
        CanPin = true;

        this.WhenAnyValue(vm => vm.IsSelected)
            .Subscribe(isSelected =>
            {
                if (isSelected && _hasPendingRequest && _pendingRequest != null)
                {
                    DiffRequest request = _pendingRequest;
                    _pendingRequest = null;
                    _hasPendingRequest = false;
                    _ = ShowPreviewRequestAsync(request);
                }
            });
    }

    public int NumberOfContextLines => GetReferenceDocument()?.NumberOfContextLines ?? DiffDocumentViewModel.DefaultNumberOfContextLines;

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public Factory? DocumentFactory
    {
        get => _documentFactory;
        private set => this.RaiseAndSetIfChanged(ref _documentFactory, value);
    }

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public IRootDock? DocumentLayout
    {
        get => _documentLayout;
        private set => this.RaiseAndSetIfChanged(ref _documentLayout, value);
    }

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public IDocumentDock? DocumentDock
    {
        get => _documentDock;
        private set => this.RaiseAndSetIfChanged(ref _documentDock, value);
    }

    public DiffDocumentViewModel? ActiveDocument => DocumentDock?.ActiveDockable as DiffDocumentViewModel;

    public void AttachDockFactory(DockFactory dockFactory)
    {
        _dockFactory = dockFactory;
        EnsureDocumentDockInitialized();
    }

    /// <summary>
    /// Queues selection-driven diff requests into the live preview document.
    /// </summary>
    public void QueueDiffRequest(DiffRequest request)
    {
        EnsureDocumentDockInitialized();

        if (IsSelected)
        {
            _ = ShowPreviewRequestAsync(request);
        }
        else
        {
            _pendingRequest = request;
            _hasPendingRequest = true;
        }
    }

    /// <summary>
    /// Opens a diff request directly as a new snapshot document without going through the live preview.
    /// </summary>
    public async Task OpenRequestAsSnapshotAsync(DiffRequest request)
    {
        EnsureDocumentDockInitialized();
        EnsureVisible();

        if (DocumentDock == null || _documentFactory == null)
        {
            _logger.Warning("Diff document dock is not initialized; unable to open diff request as snapshot document.");
            return;
        }

        if (FindMatchingSnapshot(request) is { } existingDocument)
        {
            ActivateDocument(existingDocument);
            return;
        }

        DiffDocumentViewModel document = CreateDocument(isLivePreview: false);
        if (GetReferenceDocument() is { } referenceDocument)
        {
            document.ApplyDisplayPreferencesFrom(referenceDocument);
        }

        _documentFactory.AddDockable(DocumentDock, document);
        ActivateDocument(document);
        await document.ProcessDiffRequestAsync(request);
    }

    /// <summary>
    /// Opens an explicit diff as a new snapshot document.
    /// </summary>
    public async Task Update(FileDiff diff, int scrollToLine = 0)
    {
        await OpenSnapshotAsync(diff, scrollToLine);
    }

    public async Task OpenSnapshotFromDocumentAsync(DiffDocumentViewModel sourceDocument)
    {
        if (string.IsNullOrWhiteSpace(sourceDocument.FileDiff.RightFile))
        {
            return;
        }

        await OpenSnapshotAsync(CloneFileDiff(sourceDocument.FileDiff), 0, sourceDocument);
    }

    /// <summary>
    /// Activates the diff tool in its owner dock so preview interactions are visible.
    /// </summary>
    public void EnsureVisible()
    {
        if (_dockFactory != null)
        {
            _dockFactory.ShowTool(this);
            return;
        }

        if (Owner is not IDock ownerDock)
        {
            return;
        }

        ownerDock.ActiveDockable = this;
        _documentFactory?.SetFocusedDockable(ownerDock, this);
    }

    public void Reset()
    {
        if (DocumentDock?.VisibleDockables != null)
        {
            List<IDockable> snapshots = DocumentDock.VisibleDockables
                .Where(dockable => dockable is DiffDocumentViewModel document && !ReferenceEquals(document, _livePreviewDocument))
                .ToList();

            foreach (IDockable snapshot in snapshots)
            {
                _documentFactory?.RemoveDockable(snapshot, collapse: false);
            }
        }

        _livePreviewDocument?.Reset();
        if (DocumentDock != null && _livePreviewDocument != null)
        {
            DocumentDock.ActiveDockable = _livePreviewDocument;
            _documentFactory?.SetFocusedDockable(DocumentDock, _livePreviewDocument);
        }

        _pendingRequest = null;
        _hasPendingRequest = false;
    }

    [ReactiveCommand]
    private void CloseActiveDocument()
    {
        if (_documentFactory == null || DocumentDock == null)
        {
            return;
        }

        if (ActiveDocument is not { IsLivePreview: false } activeSnapshot)
        {
            return;
        }

        _documentFactory.RemoveDockable(activeSnapshot, collapse: false);

        DiffDocumentViewModel? fallbackDocument = EnumerateSnapshotDocuments().LastOrDefault() ?? _livePreviewDocument;
        if (fallbackDocument != null)
        {
            ActivateDocument(fallbackDocument);
        }
    }

    private async Task ShowPreviewRequestAsync(DiffRequest request)
    {
        EnsureDocumentDockInitialized();
        EnsureVisible();

        if (_livePreviewDocument == null)
        {
            return;
        }

        ActivateDocument(_livePreviewDocument);
        await _livePreviewDocument.ProcessDiffRequestAsync(request);
    }

    private async Task OpenSnapshotAsync(FileDiff diff, int scrollToLine = 0, DiffDocumentViewModel? sourceDocument = null)
    {
        EnsureDocumentDockInitialized();
        EnsureVisible();

        if (_documentFactory == null || DocumentDock == null)
        {
            _logger.Warning("Diff document dock is not initialized; unable to open snapshot document.");
            return;
        }

        if (FindMatchingSnapshot(diff) is { } existingDocument)
        {
            ActivateDocument(existingDocument);
            return;
        }

        DiffDocumentViewModel document = CreateDocument(isLivePreview: false);
        if (sourceDocument != null)
        {
            document.ApplyDisplayPreferencesFrom(sourceDocument);
        }
        else if (GetReferenceDocument() is { } referenceDocument)
        {
            document.ApplyDisplayPreferencesFrom(referenceDocument);
        }

        _documentFactory.AddDockable(DocumentDock, document);
        ActivateDocument(document);
        await document.Update(diff, scrollToLine);
    }

    private void EnsureDocumentDockInitialized()
    {
        if (DocumentDock != null)
        {
            return;
        }

        var documentFactory = new Factory();
        var documentDock = new DocumentDock
        {
            Id = "DiffDocuments",
            Title = "Diff Documents",
            DockGroup = DiffDocumentsDockGroup,
            CanCreateDocument = false,
            CanClose = false,
            CanFloat = true,
            CanPin = false,
            CanDockAsDocument = true,
            CanCloseLastDockable = false,
            EnableWindowDrag = true,
            EnableGlobalDocking = false,
            VisibleDockables = documentFactory.CreateList<IDockable>(),
            EmptyContent = "No diffs open"
        };

        var documentLayout = documentFactory.CreateRootDock();
        documentLayout.Id = "DiffWorkspaceRoot";
        documentLayout.Title = "Diff Workspace";
        documentLayout.DockGroup = DiffDocumentsDockGroup;
        documentLayout.IsCollapsable = false;
        documentLayout.EnableGlobalDocking = false;
        documentLayout.ActiveDockable = documentDock;
        documentLayout.DefaultDockable = documentDock;
        documentLayout.VisibleDockables = documentFactory.CreateList<IDockable>(documentDock);

        DocumentFactory = documentFactory;
        DocumentLayout = documentLayout;
        DocumentDock = documentDock;

        documentFactory.InitLayout(documentLayout);

        _livePreviewDocument = CreateDocument(isLivePreview: true);
        documentFactory.AddDockable(documentDock, _livePreviewDocument);
        documentDock.ActiveDockable = _livePreviewDocument;
        documentDock.DefaultDockable = _livePreviewDocument;
        documentFactory.SetFocusedDockable(documentDock, _livePreviewDocument);
    }

    private DiffDocumentViewModel CreateDocument(bool isLivePreview)
    {
        var document = new DiffDocumentViewModel(
            _logger,
            _perforceService,
            _clipboardService,
            _notificationService)
        {
            Id = isLivePreview ? LivePreviewDocumentId : $"DiffDocument-{Guid.NewGuid():N}",
            DockGroup = DiffDocumentsDockGroup,
            CanClose = !isLivePreview,
            CanFloat = true,
            CanPin = false,
            CanDockAsDocument = true,
            IsLivePreview = isLivePreview
        };

        document.SetOpenSnapshotAction(OpenSnapshotFromDocumentAsync);
        if (_documentFactory != null && DocumentDock != null)
        {
            _documentFactory.InitDockable(document, DocumentDock);
        }

        return document;
    }

    private void ActivateDocument(DiffDocumentViewModel document)
    {
        if (DocumentDock == null)
        {
            return;
        }

        DocumentDock.ActiveDockable = document;
        _documentFactory?.SetFocusedDockable(DocumentDock, document);
    }

    private DiffDocumentViewModel? GetReferenceDocument()
    {
        return ActiveDocument ?? _livePreviewDocument;
    }

    private DiffDocumentViewModel? FindMatchingSnapshot(DiffRequest request)
    {
        return EnumerateSnapshotDocuments().FirstOrDefault(document => document.MatchesRequest(request));
    }

    private DiffDocumentViewModel? FindMatchingSnapshot(FileDiff diff)
    {
        return EnumerateSnapshotDocuments().FirstOrDefault(document => document.MatchesDiff(diff));
    }

    private IEnumerable<DiffDocumentViewModel> EnumerateSnapshotDocuments()
    {
        if (DocumentDock?.VisibleDockables == null)
        {
            return Enumerable.Empty<DiffDocumentViewModel>();
        }

        return DocumentDock.VisibleDockables
            .OfType<DiffDocumentViewModel>()
            .Where(document => !ReferenceEquals(document, _livePreviewDocument));
    }

    private static FileDiff CloneFileDiff(FileDiff diff)
    {
        return new FileDiff
        {
            NumContextLines = diff.NumContextLines,
            Text = diff.Text,
            Extension = diff.Extension,
            LeftFile = diff.LeftFile,
            RightFile = diff.RightFile,
            IsDiff2 = diff.IsDiff2,
            Chunks = diff.Chunks
                .Select(chunk => new DiffChunk
                {
                    Text = chunk.Text,
                    RangeInfo = chunk.RangeInfo == null
                        ? null
                        : new DiffRangeInfo(
                            chunk.RangeInfo.OldStart,
                            chunk.RangeInfo.OldCount,
                            chunk.RangeInfo.NewStart,
                            chunk.RangeInfo.NewCount)
                })
                .ToList()
        };
    }
}
