using Dock.Model.Core;
using B4U.Common;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Services.Base;
using ReactiveUI;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Dockable host for the blame workspace.
/// </summary>
public partial class BlameToolViewModel : DocumentToolViewModelBase
{
    public const string DefaultTitle = "Blame";
    private const string LivePreviewDocumentId = "BlamePreview";
    private const string BlameDocumentsDockGroup = "BlameDocuments";

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;
    private readonly Func<string, Task> _openChangeAsync;

    private BlameRequest? _pendingRequest;
    private bool _hasPendingRequest;
    private BlameDocumentViewModel? _livePreviewDocument;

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
        CanFloat = false;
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

    public BlameDocumentViewModel? ActiveDocument => ActiveDocumentAs<BlameDocumentViewModel>();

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

        if (DocumentDock == null || DocumentFactory == null)
        {
            _logger.Warning("Blame document dock is not initialized.");
            return;
        }

        ActivateOwnerTool();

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

        AddDocument(document);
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
        RemoveDocuments(EnumerateSnapshotDocuments().Cast<IDockable>());

        _livePreviewDocument?.Reset();
        ActivateFallbackDocument(_livePreviewDocument);

        _pendingRequest = null;
        _hasPendingRequest = false;
    }

    protected override void CloseActiveDocumentCore() =>
        CloseActiveDocumentCore(
            ActiveDocument,
            document => !document.IsLivePreview,
            () => EnumerateSnapshotDocuments().LastOrDefault() ?? _livePreviewDocument);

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

        EnsureDocumentDockInitialized(
            dockId: BlameDocumentsDockGroup,
            dockTitle: "Blame Documents",
            dockGroup: BlameDocumentsDockGroup,
            emptyContent: "No blame documents open",
            rootId: "BlameWorkspaceRoot",
            rootTitle: "Blame Workspace",
            initializeDocuments: (documentFactory, documentDock) =>
            {
                _livePreviewDocument = CreateDocument(isLivePreview: true);
                AddDocument(_livePreviewDocument);
                documentDock.ActiveDockable = _livePreviewDocument;
                documentDock.DefaultDockable = _livePreviewDocument;
                documentFactory.SetFocusedDockable(documentDock, _livePreviewDocument);
            });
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
            CanFloat = false,
            CanPin = false,
            CanDockAsDocument = true,
            IsLivePreview = isLivePreview
        };

        document.SetOpenSnapshotAction(OpenSnapshotFromDocumentAsync);
        InitDocument(document);

        return document;
    }

    private void ActivateDocument(BlameDocumentViewModel document)
    {
        ActivateDockable(document);
    }

    private BlameDocumentViewModel? GetReferenceDocument() => ActiveDocument ?? _livePreviewDocument;

    private BlameDocumentViewModel? FindMatchingSnapshot(BlameRequest request) =>
        EnumerateSnapshotDocuments().FirstOrDefault(document => document.MatchesRequest(request));

    private IEnumerable<BlameDocumentViewModel> EnumerateSnapshotDocuments()
    {
        return EnumerateDocumentsExcept(_livePreviewDocument);
    }
}
