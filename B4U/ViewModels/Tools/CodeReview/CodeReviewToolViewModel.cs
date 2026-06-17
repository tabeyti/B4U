using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dock.Model.Controls;
using Dock.Model.Core;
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
public partial class CodeReviewToolViewModel : DocumentToolViewModelBase
{
    public const string DefaultTitle = "Code Review";
    private const string CodeReviewDocumentsDockGroup = "CodeReviewDocuments";

    private readonly ILogger _logger;
    private readonly ICodeReviewService _codeReviewService;
    private readonly ISwarmService _swarmService;
    private readonly IDiffCoordinatorService _diffCoordinator;
    private readonly IDiffToolProvider _diffToolProvider;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IUserCacheService _userCacheService;
    private readonly IDialogService _dialogService;

    private int? _pendingReviewId;
    private CodeReviewListingViewModel? _listingDocument;

    public CodeReviewToolViewModel(
        ILogger logger,
        ICodeReviewService codeReviewService,
        ISwarmService swarmService,
        IDiffCoordinatorService diffCoordinator,
        IDiffToolProvider diffToolProvider,
        IUserCacheService userCacheService,
        IToolNavigationService toolNavigationService,
        IDialogService dialogService)
    {
        _logger = logger;
        _codeReviewService = codeReviewService;
        _swarmService = swarmService;
        _userCacheService = userCacheService;
        _diffCoordinator = diffCoordinator;
        _diffToolProvider = diffToolProvider;
        _toolNavigationService = toolNavigationService;
        _dialogService = dialogService;

        Id = "CodeReview";
        IconKey = AppIconKeys.ToolCodeReview;
        Title = DefaultTitle;
        CanClose = true;
        CanFloat = false;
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

        if (DocumentDock == null || DocumentFactory == null)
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
        DocumentFactory.AddDockable(DocumentDock, document);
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
                DocumentFactory?.RemoveDockable(snapshot, collapse: false);
            }
        }

        if (_listingDocument != null)
        {
            ActivateDocument(_listingDocument);
        }

        _pendingReviewId = null;
    }

    [ReactiveCommand]
    private void CloseActiveDocument()
    {
        if (DocumentFactory == null || DocumentDock == null)
        {
            return;
        }

        if (ActiveDocument is not { } activeDocument)
        {
            return;
        }

        DocumentFactory.RemoveDockable(activeDocument, collapse: false);

        IDockable? fallback = EnumerateReviewDocuments().LastOrDefault()
            ?? (IDockable?)_listingDocument;

        if (fallback != null)
        {
            ActivateDockable(fallback);
        }
    }

    private void EnsureDocumentDockInitialized()
    {
        EnsureDocumentDockInitialized(
            dockId: "CodeReviewDocuments",
            dockTitle: "Code Review Documents",
            dockGroup: CodeReviewDocumentsDockGroup,
            emptyContent: "No reviews open",
            rootId: "CodeReviewWorkspaceRoot",
            rootTitle: "Code Review Workspace",
            initializeDocuments: (documentFactory, documentDock) =>
            {
                // Create the listing (discovery) document - always first, unclosable.
                _listingDocument = new CodeReviewListingViewModel(_logger, _codeReviewService, _userCacheService, _toolNavigationService)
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
                documentDock.ActiveDockable = _listingDocument;
                documentDock.DefaultDockable = _listingDocument;
                documentFactory.SetFocusedDockable(documentDock, _listingDocument);
                _ = _listingDocument.LoadReviewsAsync();
            });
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
            _dialogService,
            _toolNavigationService)
        {
            Id = $"CodeReviewDocument-{Guid.NewGuid():N}",
            DockGroup = CodeReviewDocumentsDockGroup,
            CanClose = true,
            CanFloat = false,
            CanPin = false,
            CanDockAsDocument = true,
            IsLivePreview = false
        };

        if (DocumentFactory != null && DocumentDock != null)
        {
            DocumentFactory.InitDockable(document, DocumentDock);
        }

        return document;
    }

    private void ActivateDocument(CodeReviewDocumentViewModel document)
    {
        ActivateDockable(document);
    }

    private void ActivateDocument(CodeReviewListingViewModel document)
    {
        ActivateDockable(document);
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
