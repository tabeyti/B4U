using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using B4U.Common;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Dockable host for the blame workspace.
/// </summary>
public partial class BlameToolViewModel : ToolViewModelBase
{
    public const string DefaultTitle = "Blame";
    private const string LivePreviewDocumentId = "BlamePreview";
    private const string BlameDocumentsDockGroup = "BlameDocuments";

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;
    private readonly Func<string, Task> _openChangeAsync;

    private Factory? _documentFactory;
    private BlameRequest? _pendingRequest;
    private bool _hasPendingRequest;
    private BlameDocumentViewModel? _livePreviewDocument;
    private IRootDock? _documentLayout;
    private IDocumentDock? _documentDock;

    public BlameToolViewModel(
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

        Id = "Blame";
        IconKey = AppIconKeys.ToolBlame;
        Title = DefaultTitle;
        CanClose = true;
        CanFloat = true;
        CanPin = true;

        this.WhenAnyValue(vm => vm.IsSelected)
            .Subscribe(isSelected =>
            {
                if (isSelected && _hasPendingRequest && _pendingRequest != null)
                {
                    BlameRequest request = _pendingRequest;
                    _pendingRequest = null;
                    _hasPendingRequest = false;
                    _ = ShowPreviewRequestAsync(request);
                }
            });
    }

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

    public BlameDocumentViewModel? ActiveDocument => DocumentDock?.ActiveDockable as BlameDocumentViewModel;

    public void AttachDockFactory(DockFactory dockFactory)
    {
        EnsureDocumentDockInitialized();
    }

    public void QueueBlameRequest(BlameRequest request)
    {
        EnsureDocumentDockInitialized();
        if (IsSelected)
        {
            _ = ShowPreviewRequestAsync(request);
            return;
        }

        _pendingRequest = request;
        _hasPendingRequest = true;
    }

    public async Task OpenRequestAsSnapshotAsync(BlameRequest request)
    {
        EnsureDocumentDockInitialized();

        if (DocumentDock == null || _documentFactory == null)
        {
            _logger.Warning("Blame document dock is not initialized.");
            return;
        }

        if (Owner is IDock ownerDock)
        {
            ownerDock.ActiveDockable = this;
        }

        if (FindMatchingSnapshot(request) is { } existingDocument)
        {
            ActivateDocument(existingDocument);
            return;
        }

        BlameDocumentViewModel document = CreateDocument(isLivePreview: false);
        if (GetReferenceDocument() is { } referenceDocument)
        {
            document.ApplyDisplayPreferencesFrom(referenceDocument);
        }

        _documentFactory.AddDockable(DocumentDock, document);
        ActivateDocument(document);
        await document.ProcessBlameRequestAsync(request);
    }

    public async Task OpenSnapshotFromDocumentAsync(BlameDocumentViewModel sourceDocument)
    {
        if (sourceDocument.BlameFile.FileSpec.Length == 0)
        {
            return;
        }

        BlameRequest request = BlameRequest.ForFileSpec(sourceDocument.BlameFile.FileSpec)
            .WithOptions(sourceDocument.TraceMode, sourceDocument.ShowDeletedLines, sourceDocument.WhitespaceMode);
        await OpenRequestAsSnapshotAsync(request);
    }

    public void Reset()
    {
        if (DocumentDock?.VisibleDockables != null)
        {
            List<IDockable> snapshots = DocumentDock.VisibleDockables
                .Where(dockable => dockable is BlameDocumentViewModel document && !ReferenceEquals(document, _livePreviewDocument))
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
        BlameDocumentViewModel? fallbackDocument = EnumerateSnapshotDocuments().LastOrDefault() ?? _livePreviewDocument;
        if (fallbackDocument != null)
        {
            ActivateDocument(fallbackDocument);
        }
    }

    private async Task ShowPreviewRequestAsync(BlameRequest request)
    {
        EnsureDocumentDockInitialized();
        if (_livePreviewDocument == null)
        {
            return;
        }

        ActivateDocument(_livePreviewDocument);
        await _livePreviewDocument.ProcessBlameRequestAsync(request);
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
            Id = BlameDocumentsDockGroup,
            Title = "Blame Documents",
            DockGroup = BlameDocumentsDockGroup,
            CanCreateDocument = false,
            CanClose = false,
            CanFloat = true,
            CanPin = false,
            CanDockAsDocument = true,
            CanCloseLastDockable = false,
            EnableWindowDrag = true,
            EnableGlobalDocking = false,
            VisibleDockables = documentFactory.CreateList<IDockable>(),
            EmptyContent = "No blame documents open"
        };

        var documentLayout = documentFactory.CreateRootDock();
        documentLayout.Id = "BlameWorkspaceRoot";
        documentLayout.Title = "Blame Workspace";
        documentLayout.DockGroup = BlameDocumentsDockGroup;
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

    private BlameDocumentViewModel CreateDocument(bool isLivePreview)
    {
        var document = new BlameDocumentViewModel(
            _logger,
            _perforceService,
            _clipboardService,
            _notificationService,
            _openChangeAsync)
        {
            Id = isLivePreview ? LivePreviewDocumentId : $"BlameDocument-{Guid.NewGuid():N}",
            DockGroup = BlameDocumentsDockGroup,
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

    private void ActivateDocument(BlameDocumentViewModel document)
    {
        if (DocumentDock == null)
        {
            return;
        }

        DocumentDock.ActiveDockable = document;
        _documentFactory?.SetFocusedDockable(DocumentDock, document);
    }

    private BlameDocumentViewModel? GetReferenceDocument() => ActiveDocument ?? _livePreviewDocument;

    private BlameDocumentViewModel? FindMatchingSnapshot(BlameRequest request) =>
        EnumerateSnapshotDocuments().FirstOrDefault(document => document.MatchesRequest(request));

    private IEnumerable<BlameDocumentViewModel> EnumerateSnapshotDocuments()
    {
        if (DocumentDock?.VisibleDockables == null)
        {
            return Enumerable.Empty<BlameDocumentViewModel>();
        }

        return DocumentDock.VisibleDockables
            .OfType<BlameDocumentViewModel>()
            .Where(document => !ReferenceEquals(document, _livePreviewDocument));
    }
}
