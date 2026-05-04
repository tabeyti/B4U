using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using B4U.Common;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Services.Base;
using B4U.State;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Dockable host for submitted changelist details documents.
/// </summary>
public partial class ChangeDetailsToolViewModel : ToolViewModelBase
{
    public const string DefaultTitle = "Change Details";
    private const string LivePreviewDocumentId = "ChangeDetailsPreview";
    private const string ChangeDetailsDocumentsDockGroup = "ChangeDetailsDocuments";

    private readonly ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly PerforceService _perforceService;
    private readonly ISwarmService _swarmService;
    private readonly AppState _appState;
    private readonly UserSettings _userSettings;
    private readonly IToolNavigationService _toolNavigationService;

    private Factory? _documentFactory;
    private string? _pendingPreviewChangeNumber;
    private ChangeDetailsViewModel? _livePreviewDocument;
    private IRootDock? _documentLayout;
    private IDocumentDock? _documentDock;

    public ChangeDetailsToolViewModel(
        ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService,
        ISwarmService swarmService,
        AppState appState,
        UserSettings userSettings,
        IToolNavigationService toolNavigationService)
    {
        _logger = logger;
        _notificationService = notificationService;
        _perforceService = perforceService;
        _swarmService = swarmService;
        _appState = appState;
        _userSettings = userSettings;
        _toolNavigationService = toolNavigationService;

        Id = "ChangeDetails";
        IconKey = AppIconKeys.ToolChangeDetails;
        Title = DefaultTitle;
        CanClose = true;
        CanFloat = true;
        CanPin = true;

        this.WhenAnyValue(vm => vm.IsSelected)
            .Subscribe(isSelected =>
            {
                if (isSelected && !string.IsNullOrWhiteSpace(_pendingPreviewChangeNumber))
                {
                    string changeNumber = _pendingPreviewChangeNumber;
                    _pendingPreviewChangeNumber = null;
                    _ = ShowPreviewAsync(changeNumber);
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

    public ChangeDetailsViewModel? ActiveDocument => DocumentDock?.ActiveDockable as ChangeDetailsViewModel;

    public void AttachDockFactory(DockFactory dockFactory)
    {
        EnsureDocumentDockInitialized();
    }

    public void QueuePreview(string changeNumber)
    {
        EnsureDocumentDockInitialized();

        if (IsSelected)
        {
            _ = ShowPreviewAsync(changeNumber);
            return;
        }

        _pendingPreviewChangeNumber = changeNumber;
    }

    public async Task ShowPreviewAsync(string changeNumber)
    {
        EnsureDocumentDockInitialized();

        if (_livePreviewDocument == null)
        {
            return;
        }

        ActivateDocument(_livePreviewDocument);
        await _livePreviewDocument.LoadChangeAsync(changeNumber);
    }

    public async Task OpenSnapshotAsync(string changeNumber)
    {
        EnsureDocumentDockInitialized();

        if (DocumentDock == null || _documentFactory == null)
        {
            _logger.Warning("Change Details document dock is not initialized.");
            return;
        }

        if (Owner is IDock ownerDock)
        {
            ownerDock.ActiveDockable = this;
        }

        if (FindMatchingSnapshot(changeNumber) is { } existingDocument)
        {
            ActivateDocument(existingDocument);
            return;
        }

        ChangeDetailsViewModel document = CreateDocument(isLivePreview: false);
        _documentFactory.AddDockable(DocumentDock, document);
        ActivateDocument(document);
        await document.LoadChangeAsync(changeNumber);
    }

    public void Reset()
    {
        if (DocumentDock?.VisibleDockables != null)
        {
            List<IDockable> snapshots = DocumentDock.VisibleDockables
                .Where(dockable => dockable is ChangeDetailsViewModel document && !ReferenceEquals(document, _livePreviewDocument))
                .ToList();

            foreach (IDockable snapshot in snapshots)
            {
                _documentFactory?.RemoveDockable(snapshot, collapse: false);
            }
        }

        _livePreviewDocument?.ResetForConnectionChange();
        if (DocumentDock != null && _livePreviewDocument != null)
        {
            DocumentDock.ActiveDockable = _livePreviewDocument;
            _documentFactory?.SetFocusedDockable(DocumentDock, _livePreviewDocument);
        }

        _pendingPreviewChangeNumber = null;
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
        ChangeDetailsViewModel? fallbackDocument = EnumerateSnapshotDocuments().LastOrDefault() ?? _livePreviewDocument;
        if (fallbackDocument != null)
        {
            ActivateDocument(fallbackDocument);
        }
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
            Id = ChangeDetailsDocumentsDockGroup,
            Title = "Change Details Documents",
            DockGroup = ChangeDetailsDocumentsDockGroup,
            CanCreateDocument = false,
            CanClose = false,
            CanFloat = true,
            CanPin = false,
            CanDockAsDocument = true,
            CanCloseLastDockable = false,
            EnableWindowDrag = true,
            EnableGlobalDocking = false,
            VisibleDockables = documentFactory.CreateList<IDockable>(),
            EmptyContent = "No changelists open"
        };

        var documentLayout = documentFactory.CreateRootDock();
        documentLayout.Id = "ChangeDetailsWorkspaceRoot";
        documentLayout.Title = "Change Details Workspace";
        documentLayout.DockGroup = ChangeDetailsDocumentsDockGroup;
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

    private ChangeDetailsViewModel CreateDocument(bool isLivePreview)
    {
        var document = new ChangeDetailsViewModel(
            _logger,
            _notificationService,
            _perforceService,
            _swarmService,
            _appState,
            _userSettings,
            _toolNavigationService)
        {
            Id = isLivePreview ? LivePreviewDocumentId : $"ChangeDetailsDocument-{Guid.NewGuid():N}",
            DockGroup = ChangeDetailsDocumentsDockGroup,
            CanClose = !isLivePreview,
            CanFloat = true,
            CanPin = false,
            CanDockAsDocument = true,
            IsLivePreview = isLivePreview
        };

        if (_documentFactory != null && DocumentDock != null)
        {
            _documentFactory.InitDockable(document, DocumentDock);
        }

        return document;
    }

    private void ActivateDocument(ChangeDetailsViewModel document)
    {
        if (DocumentDock == null)
        {
            return;
        }

        DocumentDock.ActiveDockable = document;
        _documentFactory?.SetFocusedDockable(DocumentDock, document);
    }

    private ChangeDetailsViewModel? FindMatchingSnapshot(string changeNumber) =>
        EnumerateSnapshotDocuments()
            .FirstOrDefault(document => string.Equals(document.ChangeNumber, changeNumber, StringComparison.OrdinalIgnoreCase));

    private IEnumerable<ChangeDetailsViewModel> EnumerateSnapshotDocuments()
    {
        if (DocumentDock?.VisibleDockables == null)
        {
            return Enumerable.Empty<ChangeDetailsViewModel>();
        }

        return DocumentDock.VisibleDockables
            .OfType<ChangeDetailsViewModel>()
            .Where(document => !ReferenceEquals(document, _livePreviewDocument));
    }
}
