using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Common;
using B4U.Services.Base;

namespace B4U.ViewModels.Tools.CodeReview;

/// <summary>
/// Singleton dockable host for the code review workspace. Owns a nested document dock
/// where each opened review gets its own closable tab. Includes a listing view for
/// discovering reviews. Opening the same review ID reuses the existing tab.
/// </summary>
public partial class CodeReviewToolViewModel : ToolViewModelBase
{
    public const string DefaultTitle = "Code Review";
    private const string CodeReviewDocumentsDockGroup = "CodeReviewDocuments";

    private readonly ILogger _logger;
    private readonly ICodeReviewService _codeReviewService;
    private readonly ISwarmService _swarmService;
    private readonly IDiffCoordinatorService _diffCoordinator;
    private readonly IDiffToolProvider _diffToolProvider;
    private readonly IToolNavigationService? _toolNavigationService;
    private readonly IUserCacheService _userCacheService;

    private Factory? _documentFactory;
    private int? _pendingReviewId;
    private CodeReviewListingViewModel? _listingDocument;

    private IRootDock? _documentLayout;
    private IDocumentDock? _documentDock;

    public CodeReviewToolViewModel(
        ILogger logger,
        ICodeReviewService codeReviewService,
        ISwarmService swarmService,
        IDiffCoordinatorService diffCoordinator,
        IDiffToolProvider diffToolProvider,
        IUserCacheService userCacheService,
        IToolNavigationService? toolNavigationService = null)
    {
        _logger = logger;
        _codeReviewService = codeReviewService;
        _swarmService = swarmService;
        _userCacheService = userCacheService;
        _diffCoordinator = diffCoordinator;
        _diffToolProvider = diffToolProvider;
        _toolNavigationService = toolNavigationService;

        Id = "CodeReview";
        IconKey = AppIconKeys.ToolCodeReview;
        Title = DefaultTitle;
        CanClose = true;
        CanFloat = true;
        CanPin = true;

        this.WhenAnyValue(vm => vm.IsSelected)
            .Subscribe(isSelected =>
            {
                if (isSelected && _pendingReviewId.HasValue)
                {
                    int reviewId = _pendingReviewId.Value;
                    _pendingReviewId = null;
                    _ = OpenReviewAsSnapshotAsync(reviewId);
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

    public CodeReviewDocumentViewModel? ActiveDocument => DocumentDock?.ActiveDockable as CodeReviewDocumentViewModel;

    public void AttachDockFactory(DockFactory dockFactory)
    {
        EnsureDocumentDockInitialized();
    }

    /// <summary>
    /// Queues a review to open. If the tool is selected, opens immediately as a new tab
    /// (or reuses an existing tab for the same review). Otherwise defers until selected.
    /// </summary>
    public void QueueReviewRequest(int reviewId)
    {
        EnsureDocumentDockInitialized();

        if (IsSelected)
        {
            _ = OpenReviewAsSnapshotAsync(reviewId);
        }
        else
        {
            _pendingReviewId = reviewId;
        }
    }

    /// <summary>
    /// Opens a review as a snapshot (pinned) document.
    /// </summary>
    public async Task OpenReviewAsSnapshotAsync(int reviewId)
    {
        EnsureDocumentDockInitialized();

        if (DocumentDock == null || _documentFactory == null)
        {
            _logger.Warning("Code Review document dock is not initialized.");
            return;
        }

        if (Owner is IDock ownerDock)
        {
            ownerDock.ActiveDockable = this;
        }

        if (FindMatchingDocument(reviewId) is { } existingDocument)
        {
            ActivateDocument(existingDocument);
            return;
        }

        CodeReviewDocumentViewModel document = CreateDocument();
        _documentFactory.AddDockable(DocumentDock, document);
        ActivateDocument(document);
        await document.LoadReviewAsync(reviewId);
    }

    public void Reset()
    {
        if (DocumentDock?.VisibleDockables != null)
        {
            List<IDockable> snapshots = DocumentDock.VisibleDockables
                .OfType<CodeReviewDocumentViewModel>()
                .Cast<IDockable>()
                .ToList();

            foreach (IDockable snapshot in snapshots)
            {
                _documentFactory?.RemoveDockable(snapshot, collapse: false);
            }
        }

        if (DocumentDock != null && _listingDocument != null)
        {
            DocumentDock.ActiveDockable = _listingDocument;
            _documentFactory?.SetFocusedDockable(DocumentDock, _listingDocument);
        }

        _pendingReviewId = null;
    }

    [ReactiveCommand]
    private void CloseActiveDocument()
    {
        if (_documentFactory == null || DocumentDock == null)
        {
            return;
        }

        if (ActiveDocument is not { } activeDocument)
        {
            return;
        }

        _documentFactory.RemoveDockable(activeDocument, collapse: false);

        IDockable? fallback = EnumerateReviewDocuments().LastOrDefault()
            ?? (IDockable?)_listingDocument;

        if (fallback != null)
        {
            DocumentDock.ActiveDockable = fallback;
            _documentFactory.SetFocusedDockable(DocumentDock, fallback);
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
            Id = "CodeReviewDocuments",
            Title = "Code Review Documents",
            DockGroup = CodeReviewDocumentsDockGroup,
            CanCreateDocument = false,
            CanClose = false,
            CanFloat = true,
            CanPin = false,
            CanDockAsDocument = true,
            CanCloseLastDockable = false,
            EnableWindowDrag = true,
            EnableGlobalDocking = false,
            VisibleDockables = documentFactory.CreateList<IDockable>(),
            EmptyContent = "No reviews open"
        };

        var documentLayout = documentFactory.CreateRootDock();
        documentLayout.Id = "CodeReviewWorkspaceRoot";
        documentLayout.Title = "Code Review Workspace";
        documentLayout.DockGroup = CodeReviewDocumentsDockGroup;
        documentLayout.IsCollapsable = false;
        documentLayout.EnableGlobalDocking = false;
        documentLayout.ActiveDockable = documentDock;
        documentLayout.DefaultDockable = documentDock;
        documentLayout.VisibleDockables = documentFactory.CreateList<IDockable>(documentDock);

        DocumentFactory = documentFactory;
        DocumentLayout = documentLayout;
        DocumentDock = documentDock;
        documentFactory.InitLayout(documentLayout);

        // Create the listing (discovery) document — always first, unclosable
        _listingDocument = new CodeReviewListingViewModel(_logger, _codeReviewService, _userCacheService)
        {
            Id = "CodeReviewListing",
            DockGroup = CodeReviewDocumentsDockGroup,
            CanClose = false,
            CanFloat = false,
            CanPin = false,
            CanDockAsDocument = true
        };
        _listingDocument.SetOpenReviewAction(OnListingReviewSelected);
        documentFactory.AddDockable(documentDock, _listingDocument);

        // Start on the listing
        documentDock.ActiveDockable = _listingDocument;
        documentDock.DefaultDockable = _listingDocument;
        documentFactory.SetFocusedDockable(documentDock, _listingDocument);

        // Trigger initial listing load
        _ = _listingDocument.LoadReviewsAsync();
    }

    private void OnListingReviewSelected(int reviewId)
    {
        _ = OpenReviewAsSnapshotAsync(reviewId);
    }

    private CodeReviewDocumentViewModel CreateDocument()
    {
        var document = new CodeReviewDocumentViewModel(
            _logger,
            _codeReviewService,
            _swarmService,
            _diffCoordinator,
            _diffToolProvider,
            _toolNavigationService)
        {
            Id = $"CodeReviewDocument-{Guid.NewGuid():N}",
            DockGroup = CodeReviewDocumentsDockGroup,
            CanClose = true,
            CanFloat = true,
            CanPin = false,
            CanDockAsDocument = true,
            IsLivePreview = false
        };

        if (_documentFactory != null && DocumentDock != null)
        {
            _documentFactory.InitDockable(document, DocumentDock);
        }

        return document;
    }

    private void ActivateDocument(CodeReviewDocumentViewModel document)
    {
        if (DocumentDock == null) return;
        DocumentDock.ActiveDockable = document;
        _documentFactory?.SetFocusedDockable(DocumentDock, document);
    }

    private void ActivateDocument(CodeReviewListingViewModel document)
    {
        if (DocumentDock == null) return;
        DocumentDock.ActiveDockable = document;
        _documentFactory?.SetFocusedDockable(DocumentDock, document);
    }

    private CodeReviewDocumentViewModel? FindMatchingDocument(int reviewId) =>
        EnumerateReviewDocuments().FirstOrDefault(d => d.MatchesReviewId(reviewId));

    private IEnumerable<CodeReviewDocumentViewModel> EnumerateReviewDocuments()
    {
        if (DocumentDock?.VisibleDockables == null)
        {
            return Enumerable.Empty<CodeReviewDocumentViewModel>();
        }

        return DocumentDock.VisibleDockables
            .OfType<CodeReviewDocumentViewModel>();
    }
}
