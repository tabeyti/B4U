using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Base class for tools that host a nested <see cref="IDocumentDock"/>.
/// </summary>
public abstract partial class DocumentToolViewModelBase : ToolViewModelBase
{
    // These Dock-owned references need protected setters; keep manual setters until generator support is verified.
    private Factory? _documentFactory;
    private IRootDock? _documentLayout;
    private IDocumentDock? _documentDock;

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public Factory? DocumentFactory
    {
        get => _documentFactory;
        protected set => this.RaiseAndSetIfChanged(ref _documentFactory, value);
    }

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public IRootDock? DocumentLayout
    {
        get => _documentLayout;
        protected set => this.RaiseAndSetIfChanged(ref _documentLayout, value);
    }

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public IDocumentDock? DocumentDock
    {
        get => _documentDock;
        protected set => this.RaiseAndSetIfChanged(ref _documentDock, value);
    }

    protected void EnsureDocumentDockInitialized(
        string dockId,
        string dockTitle,
        string dockGroup,
        string emptyContent,
        string rootId,
        string rootTitle,
        Action<Factory, IDocumentDock> initializeDocuments)
    {
        if (DocumentDock != null)
        {
            return;
        }

        Factory documentFactory = new();
        DocumentDock documentDock = new()
        {
            Id = dockId,
            Title = dockTitle,
            DockGroup = dockGroup,
            CanCreateDocument = false,
            CanClose = false,
            CanFloat = false,
            CanPin = false,
            CanDockAsDocument = true,
            CanCloseLastDockable = false,
            EnableWindowDrag = true,
            EnableGlobalDocking = false,
            VisibleDockables = documentFactory.CreateList<IDockable>(),
            EmptyContent = emptyContent
        };

        IRootDock documentLayout = documentFactory.CreateRootDock();
        documentLayout.Id = rootId;
        documentLayout.Title = rootTitle;
        documentLayout.DockGroup = dockGroup;
        documentLayout.IsCollapsable = false;
        documentLayout.EnableGlobalDocking = false;
        documentLayout.ActiveDockable = documentDock;
        documentLayout.DefaultDockable = documentDock;
        documentLayout.VisibleDockables = documentFactory.CreateList<IDockable>(documentDock);

        DocumentFactory = documentFactory;
        DocumentLayout = documentLayout;
        DocumentDock = documentDock;
        documentFactory.InitLayout(documentLayout);

        initializeDocuments(documentFactory, documentDock);
    }

    protected void ActivateDockable(IDockable dockable)
    {
        if (DocumentDock == null)
        {
            return;
        }

        DocumentDock.ActiveDockable = dockable;
        DocumentFactory?.SetFocusedDockable(DocumentDock, dockable);
    }

    protected TDocument? ActiveDocumentAs<TDocument>()
        where TDocument : class, IDockable
    {
        return DocumentDock?.ActiveDockable as TDocument;
    }

    protected IEnumerable<TDocument> EnumerateDocuments<TDocument>()
        where TDocument : class, IDockable
    {
        if (DocumentDock?.VisibleDockables == null)
        {
            return Enumerable.Empty<TDocument>();
        }

        return DocumentDock.VisibleDockables.OfType<TDocument>();
    }

    protected IEnumerable<TDocument> EnumerateDocumentsExcept<TDocument>(TDocument? excludedDocument)
        where TDocument : class, IDockable
    {
        return EnumerateDocuments<TDocument>()
            .Where(document => !ReferenceEquals(document, excludedDocument));
    }

    protected bool HasInitializedDocumentDock(out Factory documentFactory, out IDocumentDock documentDock)
    {
        documentFactory = DocumentFactory!;
        documentDock = DocumentDock!;
        return documentFactory != null && documentDock != null;
    }

    protected void AddDocument(IDockable document)
    {
        if (!HasInitializedDocumentDock(out Factory documentFactory, out IDocumentDock documentDock))
        {
            return;
        }

        documentFactory.AddDockable(documentDock, document);
    }

    protected void InitDocument(IDockable document)
    {
        if (!HasInitializedDocumentDock(out Factory documentFactory, out IDocumentDock documentDock))
        {
            return;
        }

        documentFactory.InitDockable(document, documentDock);
    }

    protected void RemoveDocument(IDockable document)
    {
        DocumentFactory?.RemoveDockable(document, collapse: false);
    }

    protected void RemoveDocuments(IEnumerable<IDockable> documents)
    {
        foreach (IDockable document in documents.ToList())
        {
            RemoveDocument(document);
        }
    }

    protected void ActivateOwnerTool()
    {
        if (Owner is IDock ownerDock)
        {
            ownerDock.ActiveDockable = this;
            DocumentFactory?.SetFocusedDockable(ownerDock, this);
        }
    }

    protected void ActivateFallbackDocument(IDockable? fallbackDocument)
    {
        if (fallbackDocument != null)
        {
            ActivateDockable(fallbackDocument);
        }
    }

    protected void CloseActiveDocumentCore<TDocument>(
        TDocument? activeDocument,
        Func<TDocument, bool> canClose,
        Func<IDockable?> fallbackFactory)
        where TDocument : class, IDockable
    {
        if (DocumentFactory == null || DocumentDock == null || activeDocument == null || !canClose(activeDocument))
        {
            return;
        }

        RemoveDocument(activeDocument);
        ActivateFallbackDocument(fallbackFactory());
    }

    [ReactiveCommand]
    private void CloseActiveDocument()
    {
        CloseActiveDocumentCore();
    }

    protected abstract void CloseActiveDocumentCore();
}
